using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

/// <summary>PM-021 policy resolution for one receipt document; never invent accounts, legal approval or rates.</summary>
public sealed class ReceiptAccounting(ErpDbContext db, IExecutionScopeAccessor scopes, IPostingService posting) : IReceiptAccounting
{
    public async Task<ReceiptAccountingPlan> PrepareAsync(Guid itemId, DateOnly date, string currency, decimal quantity, decimal unitPrice, CancellationToken ct)
        => (await PrepareBatchAsync([new(itemId, quantity, unitPrice)], date, currency, ct).ConfigureAwait(false))[0];

    public async Task<IReadOnlyList<ReceiptAccountingPlan>> PrepareBatchAsync(IReadOnlyList<ReceiptAccountingInput> lines, DateOnly date, string currency, CancellationToken ct)
    {
        if (lines is null || lines.Count is < 1 or > 100 || lines.Any(l => l is null || l.ItemId == Guid.Empty || l.Quantity <= 0m || l.UnitPrice < 0m))
            throw Conflict("pur.receipt.invalid_value", "1..100 valid receipt lines required.");
        var ledgers = await db.QueryAsync("""
            SELECT l.id, l.functional_currency, fc.minor_unit, tc.minor_unit, c.accounting_regime
            FROM finance.ledger l JOIN platform.company c ON c.tenant_id = l.tenant_id AND c.id = l.company_id
            JOIN platform.currency fc ON fc.code = l.functional_currency
            JOIN platform.currency tc ON tc.code = @currency
            WHERE l.tenant_id = @tenant AND l.company_id = @company AND l.state = 'active' AND l.ledger_type = 'primary'
                AND c.state = 'active' AND fc.active AND tc.active AND l.functional_scale = fc.minor_unit
                AND l.functional_currency = c.functional_currency AND l.accounting_standard = c.accounting_regime
            ORDER BY l.id LIMIT 2 FOR SHARE OF l, c, fc, tc
            """, r => new Ledger(r.GetGuid(0), r.GetString(1), checked((int)r.GetInt64(2)), checked((int)r.GetInt64(3)), r.GetString(4)),
            ct, C(new SqlParam("currency", currency))).ConfigureAwait(false);
        if (ledgers.Count != 1) throw Conflict("pur.receipt.ledger_unresolved", "Exactly one active primary ledger matching company regime/currency is required.");
        var ledger = ledgers[0];
        if (ledger.Regime == "TT58") throw Conflict("LEGAL_BINDING_NOT_APPROVED", "TT58 statutory binding has not been verified.");
        var period = await posting.LockPeriodAsync(ledger.Id, date, ct).ConfigureAwait(false);
        var subledgers = await db.QueryAsync("""
            SELECT subledger, state FROM finance.fiscal_period_subledger
            WHERE tenant_id = @tenant AND company_id = @company AND fiscal_period_id = @period AND subledger IN ('AP', 'INV')
            ORDER BY subledger FOR SHARE
            """, r => (Kind: r.GetString(0), State: r.GetString(1)), ct, C(new SqlParam("period", period.FiscalPeriodId))).ConfigureAwait(false);
        if (subledgers.Count != 2 || subledgers.Any(s => s.State != "open"))
            throw Conflict("pur.receipt.subledger_closed", "AP and INV periods must both be open.");
        var itemIds = lines.Select(l => l.ItemId).Distinct().Order().ToArray();
        var mappings = await db.QueryAsync("""
            SELECT i.id, m.id, m.version_no, d.account_id, g.account_id, d.id, d.row_version, g.id, g.row_version
            FROM finance.posting_mapping_rule m
            JOIN finance.fiscal_period p ON p.tenant_id = m.tenant_id AND p.company_id = m.company_id AND p.id = @period
            JOIN master.item i ON i.tenant_id = m.tenant_id AND i.id = ANY(@items) AND i.status = 'active'
                AND i.item_type <> 'service' AND i.default_inventory_role = m.debit_role
            JOIN master.coa_account_role_binding d ON d.tenant_id = m.tenant_id AND d.company_id = m.company_id
                AND d.regime_id = m.regime_id AND d.fiscal_year = p.fiscal_year AND d.account_role = m.debit_role
            JOIN master.coa_account_role_binding g ON g.tenant_id = m.tenant_id AND g.company_id = m.company_id
                AND g.regime_id = m.regime_id AND g.fiscal_year = p.fiscal_year AND g.account_role = m.credit_role
            WHERE m.tenant_id = @tenant AND m.company_id = @company AND m.regime_id = @regime
                AND m.event_type = 'PM-021' AND m.credit_role = 'grni' AND m.tax_role IS NULL
                AND m.status = 'active' AND m.approved_by IS NOT NULL AND m.approved_at IS NOT NULL AND m.approved_by <> m.created_by
                AND d.binding_status = 'active' AND g.binding_status = 'active'
                AND cardinality(d.required_dimensions) = 0 AND cardinality(g.required_dimensions) = 0
            ORDER BY i.id, m.id LIMIT 201 FOR SHARE OF i, m, d, g
            """, r => (ItemId: r.GetGuid(0), Policy: new Mapping(r.GetGuid(1), r.GetInt64(2), r.GetGuid(3), r.GetGuid(4),
                r.GetGuid(5), r.GetInt64(6), r.GetGuid(7), r.GetInt64(8))), ct,
            C(new SqlParam("period", period.FiscalPeriodId), new SqlParam("items", itemIds, NpgsqlDbType.Array | NpgsqlDbType.Uuid), new SqlParam("regime", ledger.Regime))).ConfigureAwait(false);
        var grouped = mappings.ToLookup(m => m.ItemId, m => m.Policy);
        var policies = new Dictionary<Guid, Mapping>();
        foreach (var item in itemIds)
        {
            var selected = grouped[item].ToArray();
            if (selected.Length != 1 || selected[0].InventoryAccount == selected[0].GrniAccount)
                throw Conflict("ACCOUNT_MAPPING_MISSING", "One approved PM-021 mapping and distinct active fiscal-year inventory/GRNI bindings are required per item.");
            policies.Add(item, selected[0]);
        }
        var rate = 1m; var basis = "per_unit_of_from";
        string? rateType = null; DateOnly? rateDate = null;
        if (currency != ledger.Currency)
        {
            var rates = await db.QueryAsync("""
                SELECT rate, quote_basis, rate_type, effective_date FROM master.exchange_rate
                WHERE tenant_id = @tenant AND company_id = @company AND from_currency = @currency
                    AND to_currency = @functional AND rate_type = 'spot' AND effective_date = @date AND status = 'approved'
                    AND approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> created_by
                ORDER BY id LIMIT 2 FOR SHARE
                """, r => new Rate(r.GetDecimal(0), r.GetString(1), r.GetString(2), r.GetFieldValue<DateOnly>(3)), ct,
                C(new SqlParam("currency", currency), new SqlParam("functional", ledger.Currency), new SqlParam("date", date, NpgsqlDbType.Date))).ConfigureAwait(false);
            if (rates.Count != 1 || rates[0].Value <= 0m) throw Conflict("pur.receipt.exchange_rate_missing", "Exactly one approved spot rate on the receipt date is required.");
            rate = rates[0].Value; basis = rates[0].Basis; rateType = rates[0].Type; rateDate = rates[0].Date;
        }
        return lines.Select(line =>
        {
            var mapping = policies[line.ItemId];
            var amount = PurchasingMath.ComputeAmount(line.Quantity, line.UnitPrice, ledger.TransactionScale);
            var functional = RoundingPolicy.Default.Round(basis == "per_unit_of_to"
                ? RoundingPolicy.Divide(amount, rate, "exchangeRate") : RoundingPolicy.Multiply(amount, rate, "exchangeRate"), ledger.Scale);
            if (functional <= 0m) throw Conflict("pur.receipt.zero_value", "A positive receipt value is required for PM-021.");
            var cost = RoundingPolicy.Default.Round(RoundingPolicy.Divide(functional, line.Quantity, "quantity"), 8);
            if (!DecimalText.TryParse(DecimalText.Format(functional), 8, 20, out _) || !DecimalText.TryParse(DecimalText.Format(cost), 8, 20, out _))
                throw new ErpException(PlatformErrors.NumericOverflow("receiptValue"));
            return new ReceiptAccountingPlan(ledger.Id, ledger.Currency, ledger.Scale, amount, functional, cost, currency, rate, basis,
                rateType, rateDate, mapping.InventoryAccount, mapping.GrniAccount,
                $"{ledger.Regime}/PM-021/{mapping.Id:D}:{mapping.Version}/roles/{mapping.InventoryBinding:D}:{mapping.InventoryVersion}/{mapping.GrniBinding:D}:{mapping.GrniVersion}");
        }).ToArray();
    }

    private SqlParam[] C(params SqlParam[] parameters) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. parameters];
    private static ErpException Conflict(string code, string message) => new(new ErpError(code, ErrorKind.Conflict, message));
    private sealed record Ledger(Guid Id, string Currency, int Scale, int TransactionScale, string Regime);
    private sealed record Mapping(Guid Id, long Version, Guid InventoryAccount, Guid GrniAccount, Guid InventoryBinding, long InventoryVersion, Guid GrniBinding, long GrniVersion);
    private sealed record Rate(decimal Value, string Basis, string Type, DateOnly Date);
}
