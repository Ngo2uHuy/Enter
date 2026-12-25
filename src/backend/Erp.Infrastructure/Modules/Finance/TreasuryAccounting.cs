using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

/// <summary>PM-030 / PM-050 authoritative accounting for CAS-02 cash/bank payment release.</summary>
public sealed class TreasuryAccounting(ErpDbContext db, IExecutionScopeAccessor scopes, IPostingService posting) : ITreasuryAccounting
{
    public async Task<SubledgerPostingPlan> PrepareCashPaymentAsync(Guid ledgerId, Guid cashAccountId, string direction, DateOnly paymentDate,
        string currency, decimal amount, Guid? apInvoiceId, CancellationToken ct)
    {
        if (amount <= 0m)
            throw Conflict("cas.payment.invalid_value", "Positive payment amount is required for posting.");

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
            ?? throw Conflict("cas.payment.ledger_unresolved", "Active primary ledger matching company regime/currency is required.");

        if (ledger.Regime == "TT58")
            throw Conflict("LEGAL_BINDING_NOT_APPROVED", "TT58 statutory binding has not been verified.");

        var period = await posting.LockPeriodAsync(ledger.Id, paymentDate, ct).ConfigureAwait(false);
        var neededSubledgers = apInvoiceId is not null ? new[] { "AP", "CAS" } : new[] { "CAS" };
        var subledgers = await db.QueryAsync("""
            SELECT subledger, state FROM finance.fiscal_period_subledger
            WHERE tenant_id = @tenant AND company_id = @company AND fiscal_period_id = @period AND subledger = ANY(@subs)
            ORDER BY subledger FOR SHARE
            """, r => (Kind: r.GetString(0), State: r.GetString(1)), ct,
            C(new SqlParam("period", period.FiscalPeriodId), new SqlParam("subs", neededSubledgers, NpgsqlDbType.Array | NpgsqlDbType.Text))).ConfigureAwait(false);
        if (subledgers.Count != neededSubledgers.Length || subledgers.Any(s => s.State != "open"))
            throw Conflict("cas.payment.subledger_closed", "Required CAS/AP fiscal subledger periods must be open.");

        var cashGlAccount = await db.QuerySingleOrDefaultAsync("""
            SELECT gl_account_id FROM treasury.cash_account
            WHERE tenant_id = @tenant AND company_id = @company AND id = @cid AND currency_code = @currency AND status = 'active'
            FOR SHARE
            """, r => r.GetGuid(0), ct, C(new SqlParam("cid", cashAccountId), new SqlParam("currency", currency))).ConfigureAwait(false);
        if (cashGlAccount == Guid.Empty)
            throw Conflict("cas.payment.cash_account_unresolved", "Active cash/bank account matching payment currency is required.");

        var eventType = apInvoiceId is not null ? "PM-030" : "PM-050";
        var mappings = await db.QueryAsync("""
            SELECT m.id, m.version_no, d.account_id, cr.account_id, d.id, d.row_version, cr.id, cr.row_version
            FROM finance.posting_mapping_rule m
            JOIN finance.fiscal_period p ON p.tenant_id = m.tenant_id AND p.company_id = m.company_id AND p.id = @period
            JOIN master.coa_account_role_binding d ON d.tenant_id = m.tenant_id AND d.company_id = m.company_id
                AND d.regime_id = m.regime_id AND d.fiscal_year = p.fiscal_year AND d.account_role = m.debit_role
            JOIN master.coa_account_role_binding cr ON cr.tenant_id = m.tenant_id AND cr.company_id = m.company_id
                AND cr.regime_id = m.regime_id AND cr.fiscal_year = p.fiscal_year AND cr.account_role = m.credit_role
            WHERE m.tenant_id = @tenant AND m.company_id = @company AND m.regime_id = @regime
                AND m.event_type = @evt AND m.status = 'active'
                AND m.approved_by IS NOT NULL AND m.approved_at IS NOT NULL AND m.approved_by <> m.created_by
                AND d.binding_status = 'active' AND cr.binding_status = 'active'
                AND cardinality(d.required_dimensions) = 0 AND cardinality(cr.required_dimensions) = 0
            ORDER BY m.id LIMIT 2 FOR SHARE OF m, d, cr
            """, r => new Mapping(r.GetGuid(0), r.GetInt64(1), r.GetGuid(2), r.GetGuid(3), r.GetGuid(4), r.GetInt64(5), r.GetGuid(6), r.GetInt64(7)),
            ct, C(new SqlParam("period", period.FiscalPeriodId), new SqlParam("regime", ledger.Regime), new SqlParam("evt", eventType))).ConfigureAwait(false);
        if (mappings.Count != 1)
            throw Conflict("ACCOUNT_MAPPING_MISSING", $"One approved {eventType} mapping with active fiscal-year bindings is required.");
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
                C(new SqlParam("currency", currency), new SqlParam("functional", ledger.Currency), new SqlParam("date", paymentDate, NpgsqlDbType.Date))).ConfigureAwait(false);
            if (rates.Count != 1 || rates[0].Value <= 0m)
                throw Conflict("cas.payment.exchange_rate_missing", "Exactly one approved spot rate on the payment date is required.");
            rate = rates[0].Value;
            basis = rates[0].Basis;
            rateType = rates[0].Type;
            rateDate = rates[0].Date;
        }

        var functional = RoundingPolicy.Default.Round(basis == "per_unit_of_to"
            ? RoundingPolicy.Divide(amount, rate, "exchangeRate") : RoundingPolicy.Multiply(amount, rate, "exchangeRate"), ledger.Scale);
        if (functional <= 0m)
            throw Conflict("cas.payment.zero_value", "A positive functional payment amount is required.");

        Guid debitAccount;
        Guid creditAccount;
        if (apInvoiceId is not null || direction == "payment")
        {
            debitAccount = map.DebitAccount;
            creditAccount = cashGlAccount;
        }
        else
        {
            debitAccount = cashGlAccount;
            creditAccount = map.CreditAccount;
        }

        if (debitAccount == creditAccount)
            throw Conflict("ACCOUNT_MAPPING_MISSING", "Payment debit and credit accounts must be distinct.");

        PostingLine[] lines =
        [
            new(debitAccount, [], functional, 0m, $"{eventType} debit", currency, amount, 0m, rate, basis, rateType, rateDate),
            new(creditAccount, [], 0m, functional, $"{eventType} credit", currency, 0m, amount, rate, basis, rateType, rateDate),
        ];

        var policyVersion = $"{ledger.Regime}/{eventType}/{map.Id:D}:{map.Version}/roles/{map.DebitBinding:D}:{map.DebitVersion}/{map.CreditBinding:D}:{map.CreditVersion}";
        return new SubledgerPostingPlan(policyVersion, eventType, lines);
    }

    private SqlParam[] C(params SqlParam[] parameters) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. parameters];
    private static ErpException Conflict(string code, string message) => new(new ErpError(code, ErrorKind.Conflict, message));
    private sealed record Ledger(Guid Id, string Currency, int Scale, int TransactionScale, string Regime);
    private sealed record Mapping(Guid Id, long Version, Guid DebitAccount, Guid CreditAccount, Guid DebitBinding, long DebitVersion, Guid CreditBinding, long CreditVersion);
    private sealed record Rate(decimal Value, string Basis, string Type, DateOnly Date);
}
