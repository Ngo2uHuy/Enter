using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

/// <summary>PUR-04 service acceptance accounting: posts service expense/accrual to GRNI without warehouse inventory movement.</summary>
public sealed class ServiceAcceptanceAccounting(ErpDbContext db, IExecutionScopeAccessor scopes, IPostingService posting) : IServiceAcceptanceAccounting
{
    public async Task<ReceiptAccountingPlan> PrepareServiceAcceptanceAsync(Guid itemId, DateOnly date, string currency, decimal quantity, decimal unitPrice, CancellationToken ct)
    {
        if (itemId == Guid.Empty || quantity <= 0m || unitPrice < 0m)
            throw Conflict("pur.service.invalid_value", "Valid service item, positive quantity and non-negative unit price are required.");

        var ledgers = await db.QueryAsync("""
            SELECT l.id, l.functional_currency, fc.minor_unit, tc.minor_unit, c.accounting_regime
            FROM finance.ledger l
            JOIN platform.company c ON c.tenant_id = l.tenant_id AND c.id = l.company_id
            JOIN platform.currency fc ON fc.code = l.functional_currency
            JOIN platform.currency tc ON tc.code = @currency
            WHERE l.tenant_id = @tenant AND l.company_id = @company AND l.state = 'active' AND l.ledger_type = 'primary'
                AND c.state = 'active' AND fc.active AND tc.active AND l.functional_scale = fc.minor_unit
                AND l.functional_currency = c.functional_currency AND l.accounting_standard = c.accounting_regime
            ORDER BY l.id LIMIT 2 FOR SHARE OF l, c, fc, tc
            """, r => new Ledger(r.GetGuid(0), r.GetString(1), checked((int)r.GetInt64(2)), checked((int)r.GetInt64(3)), r.GetString(4)),
            ct, C(new SqlParam("currency", currency))).ConfigureAwait(false);
        if (ledgers.Count != 1)
            throw Conflict("pur.service.ledger_unresolved", "Exactly one active primary ledger matching company regime/currency is required.");
        var ledger = ledgers[0];
        if (ledger.Regime == "TT58")
            throw Conflict("LEGAL_BINDING_NOT_APPROVED", "TT58 statutory binding has not been verified.");

        var period = await posting.LockPeriodAsync(ledger.Id, date, ct).ConfigureAwait(false);
        var apOpen = await db.QuerySingleOrDefaultAsync("""
            SELECT state FROM finance.fiscal_period_subledger
            WHERE tenant_id = @tenant AND company_id = @company AND fiscal_period_id = @period AND subledger = 'AP'
            FOR SHARE
            """, r => r.GetString(0), ct, C(new SqlParam("period", period.FiscalPeriodId))).ConfigureAwait(false);
        if (apOpen != "open")
            throw Conflict("pur.service.subledger_closed", "AP fiscal subledger period must be open.");

        var mappings = await db.QueryAsync("""
            SELECT m.id, m.version_no, d.account_id, g.account_id, d.id, d.row_version, g.id, g.row_version
            FROM finance.posting_mapping_rule m
            JOIN finance.fiscal_period p ON p.tenant_id = m.tenant_id AND p.company_id = m.company_id AND p.id = @period
            JOIN master.item i ON i.tenant_id = m.tenant_id AND i.id = @item AND i.status = 'active' AND i.item_type = 'service'
            JOIN master.coa_account_role_binding d ON d.tenant_id = m.tenant_id AND d.company_id = m.company_id
                AND d.regime_id = m.regime_id AND d.fiscal_year = p.fiscal_year AND d.account_role = m.debit_role
            JOIN master.coa_account_role_binding g ON g.tenant_id = m.tenant_id AND g.company_id = m.company_id
                AND g.regime_id = m.regime_id AND g.fiscal_year = p.fiscal_year AND g.account_role = m.credit_role
            WHERE m.tenant_id = @tenant AND m.company_id = @company AND m.regime_id = @regime
                AND m.event_type = 'PM-021' AND m.credit_role = 'grni' AND m.tax_role IS NULL
                AND m.status = 'active' AND m.approved_by IS NOT NULL AND m.approved_at IS NOT NULL AND m.approved_by <> m.created_by
                AND d.binding_status = 'active' AND g.binding_status = 'active'
                AND cardinality(d.required_dimensions) = 0 AND cardinality(g.required_dimensions) = 0
            ORDER BY m.id LIMIT 2 FOR SHARE OF i, m, d, g
            """, r => new Mapping(r.GetGuid(0), r.GetInt64(1), r.GetGuid(2), r.GetGuid(3), r.GetGuid(4), r.GetInt64(5), r.GetGuid(6), r.GetInt64(7)),
            ct, C(new SqlParam("period", period.FiscalPeriodId), new SqlParam("item", itemId), new SqlParam("regime", ledger.Regime))).ConfigureAwait(false);
        if (mappings.Count != 1 || mappings[0].ExpenseAccount == mappings[0].GrniAccount)
            throw Conflict("ACCOUNT_MAPPING_MISSING", "One approved PM-021 service mapping and active service item/GRNI bindings are required.");
        var map = mappings[0];

        var rate = 1m;
        var basis = "per_unit_of_from";
        string? rateType = null;
        DateOnly? rateDate = null;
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
            if (rates.Count != 1 || rates[0].Value <= 0m)
                throw Conflict("pur.service.exchange_rate_missing", "Exactly one approved spot rate on the acceptance date is required.");
            rate = rates[0].Value;
            basis = rates[0].Basis;
            rateType = rates[0].Type;
            rateDate = rates[0].Date;
        }

        var amount = PurchasingMath.ComputeAmount(quantity, unitPrice, ledger.TransactionScale);
        var functional = RoundingPolicy.Default.Round(basis == "per_unit_of_to"
            ? RoundingPolicy.Divide(amount, rate, "exchangeRate") : RoundingPolicy.Multiply(amount, rate, "exchangeRate"), ledger.Scale);
        if (functional <= 0m)
            throw Conflict("pur.service.zero_value", "A positive service acceptance value is required.");
        var cost = RoundingPolicy.Default.Round(RoundingPolicy.Divide(functional, quantity, "quantity"), 8);
        return new ReceiptAccountingPlan(ledger.Id, ledger.Currency, ledger.Scale, amount, functional, cost, currency, rate, basis,
            rateType, rateDate, map.ExpenseAccount, map.GrniAccount,
            $"{ledger.Regime}/PM-021-SVC/{map.Id:D}:{map.Version}/roles/{map.ExpenseBinding:D}:{map.ExpenseVersion}/{map.GrniBinding:D}:{map.GrniVersion}");
    }

    private SqlParam[] C(params SqlParam[] parameters) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. parameters];
    private static ErpException Conflict(string code, string message) => new(new ErpError(code, ErrorKind.Conflict, message));
    private sealed record Ledger(Guid Id, string Currency, int Scale, int TransactionScale, string Regime);
    private sealed record Mapping(Guid Id, long Version, Guid ExpenseAccount, Guid GrniAccount, Guid ExpenseBinding, long ExpenseVersion, Guid GrniBinding, long GrniVersion);
    private sealed record Rate(decimal Value, string Basis, string Type, DateOnly Date);
}
