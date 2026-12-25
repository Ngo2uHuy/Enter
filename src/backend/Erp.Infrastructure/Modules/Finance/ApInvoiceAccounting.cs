using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

/// <summary>PM-022 authoritative accounting for AP-01: clears GRNI at receipt lineage, allocates price/FX delta, posts input VAT and AP control.</summary>
public sealed class ApInvoiceAccounting(ErpDbContext db, IExecutionScopeAccessor scopes, IPostingService posting) : IApInvoiceAccounting
{
    public async Task<SubledgerPostingPlan> PrepareApInvoiceAsync(Guid ledgerId, DateOnly invoiceDate, string currency, decimal exchangeRate,
        decimal subtotal, decimal tax, IReadOnlyList<ApInvoiceLineBasis> lines, CancellationToken ct)
    {
        if (subtotal < 0m || tax < 0m || subtotal + tax <= 0m || exchangeRate <= 0m)
            throw Conflict("ap.invoice.invalid_value", "Positive invoice total and exchange rate are required for PM-022.");

        var ledger = await db.QuerySingleOrDefaultAsync("""
            SELECT l.id, l.functional_currency, fc.minor_unit, tc.minor_unit, c.accounting_regime
            FROM finance.ledger l
            JOIN platform.company c ON c.tenant_id = l.tenant_id AND c.id = l.company_id
            JOIN platform.currency fc ON fc.code = l.functional_currency
            JOIN platform.currency tc ON tc.code = @currency
            WHERE l.tenant_id = @tenant AND l.company_id = @company AND l.id = @ledger
                AND l.state = 'active' AND l.ledger_type = 'primary' AND c.state = 'active'
                AND fc.active AND tc.active AND l.functional_scale = fc.minor_unit
                AND l.functional_currency = c.functional_currency AND l.accounting_standard = c.accounting_regime
            FOR SHARE OF l, c, fc, tc
            """, r => new Ledger(r.GetGuid(0), r.GetString(1), checked((int)r.GetInt64(2)), checked((int)r.GetInt64(3)), r.GetString(4)),
            ct, C(new SqlParam("ledger", ledgerId), new SqlParam("currency", currency))).ConfigureAwait(false)
            ?? throw Conflict("ap.invoice.ledger_unresolved", "Active primary ledger matching company regime/currency is required.");

        if (ledger.Regime == "TT58")
            throw Conflict("LEGAL_BINDING_NOT_APPROVED", "TT58 statutory binding has not been verified.");

        var period = await posting.LockPeriodAsync(ledger.Id, invoiceDate, ct).ConfigureAwait(false);
        var apOpen = await db.QuerySingleOrDefaultAsync("""
            SELECT state FROM finance.fiscal_period_subledger
            WHERE tenant_id = @tenant AND company_id = @company AND fiscal_period_id = @period AND subledger = 'AP'
            FOR SHARE
            """, r => r.GetString(0), ct, C(new SqlParam("period", period.FiscalPeriodId))).ConfigureAwait(false);
        if (apOpen != "open")
            throw Conflict("ap.invoice.subledger_closed", "AP fiscal subledger period must be open.");

        var mappings = await db.QueryAsync("""
            SELECT m.id, m.version_no, d.account_id, cr.account_id, tx.account_id, d.id, d.row_version, cr.id, cr.row_version
            FROM finance.posting_mapping_rule m
            JOIN finance.fiscal_period p ON p.tenant_id = m.tenant_id AND p.company_id = m.company_id AND p.id = @period
            JOIN master.coa_account_role_binding d ON d.tenant_id = m.tenant_id AND d.company_id = m.company_id
                AND d.regime_id = m.regime_id AND d.fiscal_year = p.fiscal_year AND d.account_role = m.debit_role
            JOIN master.coa_account_role_binding cr ON cr.tenant_id = m.tenant_id AND cr.company_id = m.company_id
                AND cr.regime_id = m.regime_id AND cr.fiscal_year = p.fiscal_year AND cr.account_role = m.credit_role
            LEFT JOIN master.coa_account_role_binding tx ON tx.tenant_id = m.tenant_id AND tx.company_id = m.company_id
                AND tx.regime_id = m.regime_id AND tx.fiscal_year = p.fiscal_year AND tx.account_role = m.tax_role AND tx.binding_status = 'active'
            WHERE m.tenant_id = @tenant AND m.company_id = @company AND m.regime_id = @regime
                AND m.event_type = 'PM-022' AND m.status = 'active'
                AND m.approved_by IS NOT NULL AND m.approved_at IS NOT NULL AND m.approved_by <> m.created_by
                AND d.binding_status = 'active' AND cr.binding_status = 'active'
                AND cardinality(d.required_dimensions) = 0 AND cardinality(cr.required_dimensions) = 0
            ORDER BY m.id LIMIT 2 FOR SHARE OF m, d, cr
            """, r => new Mapping(r.GetGuid(0), r.GetInt64(1), r.GetGuid(2), r.GetGuid(3), r.GetNullableGuid(4),
                r.GetGuid(5), r.GetInt64(6), r.GetGuid(7), r.GetInt64(8)),
            ct, C(new SqlParam("period", period.FiscalPeriodId), new SqlParam("regime", ledger.Regime))).ConfigureAwait(false);
        if (mappings.Count != 1 || mappings[0].DebitAccount == mappings[0].CreditAccount)
            throw Conflict("ACCOUNT_MAPPING_MISSING", "One approved PM-022 mapping with active fiscal-year bindings is required.");
        var map = mappings[0];

        if (tax > 0m && map.TaxAccount is null)
            throw Conflict("ACCOUNT_MAPPING_MISSING", "Active input VAT account binding is required when invoice tax > 0.");

        var fxRate = currency == ledger.Currency ? 1m : exchangeRate;
        var netFunc = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(subtotal, fxRate, "exchangeRate"), ledger.Scale);
        var taxFunc = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(tax, fxRate, "exchangeRate"), ledger.Scale);
        var totalFunc = netFunc + taxFunc;
        if (totalFunc <= 0m)
            throw Conflict("ap.invoice.zero_value", "A positive functional invoice total is required for PM-022.");

        var postingLines = new List<PostingLine>();
        var receiptIds = lines.Where(l => l.ReceiptId is not null).Select(l => l.ReceiptId!.Value).Distinct().Order().ToArray();
        var receipts = new Dictionary<Guid, ReceiptLineBasis>();
        if (receiptIds.Length > 0)
        {
            var rows = await db.QueryAsync("""
                SELECT id, quantity, functional_amount, grni_account_id, inventory_account_id
                FROM purchasing.goods_receipt
                WHERE tenant_id = @tenant AND company_id = @company AND id = ANY(@ids) AND status = 'posted'
                ORDER BY id FOR SHARE
                """, r => new ReceiptLineBasis(r.GetGuid(0), r.GetDecimal(1), r.IsDBNull(2) ? null : r.GetDecimal(2), r.GetNullableGuid(3), r.GetNullableGuid(4)),
                ct, C(new SqlParam("ids", receiptIds, NpgsqlDbType.Array | NpgsqlDbType.Uuid))).ConfigureAwait(false);
            foreach (var row in rows) receipts[row.Id] = row;
        }

        if (receiptIds.Length > 0)
        {
            var remainingNetFunc = netFunc;
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                var lineNetFunc = i == lines.Count - 1
                    ? remainingNetFunc
                    : RoundingPolicy.Default.Round(RoundingPolicy.Multiply(line.NetAmount, fxRate, "exchangeRate"), ledger.Scale);
                remainingNetFunc -= lineNetFunc;

                if (line.ReceiptId is { } rid && receipts.TryGetValue(rid, out var rec) && rec.FunctionalAmount is { } recFunc && rec.BaseQuantity > 0m)
                {
                    var grniAccount = rec.GrniAccountId ?? map.DebitAccount;
                    var varAccount = rec.InventoryAccountId ?? map.DebitAccount;
                    var grniClear = RoundingPolicy.Default.Round(RoundingPolicy.Divide(RoundingPolicy.Multiply(recFunc, line.Quantity, "quantity"), rec.BaseQuantity, "baseQuantity"), ledger.Scale);
                    if (grniClear > 0m)
                    {
                        postingLines.Add(new PostingLine(grniAccount, [], grniClear, 0m, "PM-022 GRNI clearing", currency, line.NetAmount, 0m, fxRate, "per_unit_of_from", "invoice", invoiceDate));
                    }
                    var delta = lineNetFunc - grniClear;
                    if (delta > 0m)
                    {
                        postingLines.Add(new PostingLine(varAccount, [], delta, 0m, "PM-022 price/FX variance", currency, 0m, 0m, fxRate, "per_unit_of_from", "invoice", invoiceDate));
                    }
                    else if (delta < 0m)
                    {
                        postingLines.Add(new PostingLine(varAccount, [], 0m, -delta, "PM-022 price/FX variance credit", currency, 0m, 0m, fxRate, "per_unit_of_from", "invoice", invoiceDate));
                    }
                }
                else if (lineNetFunc > 0m)
                {
                    postingLines.Add(new PostingLine(map.DebitAccount, [], lineNetFunc, 0m, "PM-022 AP invoice net", currency, line.NetAmount, 0m, fxRate, "per_unit_of_from", "invoice", invoiceDate));
                }
            }
        }
        else if (netFunc > 0m)
        {
            postingLines.Add(new PostingLine(map.DebitAccount, [], netFunc, 0m, "PM-022 AP invoice net (2-way)", currency, subtotal, 0m, fxRate, "per_unit_of_from", "invoice", invoiceDate));
        }

        if (taxFunc > 0m)
        {
            postingLines.Add(new PostingLine(map.TaxAccount!.Value, [], taxFunc, 0m, "PM-022 input VAT", currency, tax, 0m, fxRate, "per_unit_of_from", "invoice", invoiceDate));
        }

        postingLines.Add(new PostingLine(map.CreditAccount, [], 0m, totalFunc, "PM-022 AP control", currency, 0m, subtotal + tax, fxRate, "per_unit_of_from", "invoice", invoiceDate));

        var policyVersion = $"{ledger.Regime}/PM-022/{map.Id:D}:{map.Version}/roles/{map.DebitBinding:D}:{map.DebitVersion}/{map.CreditBinding:D}:{map.CreditVersion}";
        return new SubledgerPostingPlan(policyVersion, "PM-022", postingLines);
    }

    private SqlParam[] C(params SqlParam[] parameters) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. parameters];
    private static ErpException Conflict(string code, string message) => new(new ErpError(code, ErrorKind.Conflict, message));
    private sealed record Ledger(Guid Id, string Currency, int Scale, int TransactionScale, string Regime);
    private sealed record Mapping(Guid Id, long Version, Guid DebitAccount, Guid CreditAccount, Guid? TaxAccount, Guid DebitBinding, long DebitVersion, Guid CreditBinding, long CreditVersion);
    private sealed record ReceiptLineBasis(Guid Id, decimal BaseQuantity, decimal? FunctionalAmount, Guid? GrniAccountId, Guid? InventoryAccountId);
}
