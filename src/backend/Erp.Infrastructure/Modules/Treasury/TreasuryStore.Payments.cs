using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Treasury.Application;
using Erp.Core.Modules.Treasury.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Treasury;

public sealed partial class TreasuryStore
{
    private const string PaySel = "SELECT id, ledger_id, cash_account_id, direction, payment_date, party_id, ap_invoice_id, currency_code, amount, beneficiary_snapshot, purpose, state, journal_id, created_by, approved_by, released_by, row_version FROM treasury.cash_payment WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<CashPaymentDto>> ListPaymentsAsync(string? state, int limit, CancellationToken ct)
        => await db.QueryAsync(PaySel + "AND (@st::text IS NULL OR state = @st) ORDER BY payment_date DESC LIMIT @lim", ReadPay, ct, C(SqlParam.Text("st", state), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CashPaymentDto?> GetPaymentAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(PaySel + "AND id = @id", ReadPay, ct, C(new SqlParam("id", id)));
    public async Task<ApInvoicePaymentEligibility?> GetApInvoiceForPaymentAsync(Guid apInvoiceId, CancellationToken ct)
    {
        // Same order as AP matching/posting: sorted PO sources, receipts, then invoice.
        await db.ExecuteAsync("SELECT payables.lock_invoice_match_sources(@tenant, @company, @id)", ct, C(new SqlParam("id", apInvoiceId))).ConfigureAwait(false);
        return await db.QuerySingleOrDefaultAsync("""
            SELECT ledger_id, party_id, currency_code, state, journal_id, is_held, open_amount,
                   payables.invoice_match_ready(@tenant, @company, id)
              FROM payables.supplier_invoice
             WHERE tenant_id = @tenant AND company_id = @company AND id = @id
             FOR UPDATE
            """, r => new ApInvoicePaymentEligibility(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3),
                r.GetNullableGuid(4), r.GetBoolean(5), r.GetDecimal(6), r.GetBoolean(7)), ct, C(new SqlParam("id", apInvoiceId))).ConfigureAwait(false);
    }
    public Task InsertPaymentAsync(CashPaymentDto p, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO treasury.cash_payment (tenant_id, company_id, id, ledger_id, cash_account_id, direction, payment_date, party_id, ap_invoice_id, currency_code, amount, beneficiary_snapshot, purpose, state, created_by) VALUES (@tenant, @company, @id, @lid, @cid, @dir, @dt, @pid, @aid, @cur, @amt, @ben, @purp, 'draft', @by)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("lid", p.LedgerId), new SqlParam("cid", p.CashAccountId), new SqlParam("dir", p.Direction), new SqlParam("dt", p.PaymentDate, NpgsqlDbType.Date), SqlParam.Uuid("pid", p.PartyId), SqlParam.Uuid("aid", p.ApInvoiceId), new SqlParam("cur", p.CurrencyCode), new SqlParam("amt", amt), new SqlParam("ben", p.BeneficiarySnapshot), new SqlParam("purp", p.Purpose), new SqlParam("by", p.CreatedBy)));
    public async Task UpdatePaymentAsync(CashPaymentDto p, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE treasury.cash_payment SET state = @st, approved_by = @ab, released_by = @rb, released_at = CASE WHEN @rb IS NOT NULL AND released_at IS NULL THEN clock_timestamp() ELSE released_at END, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("st", p.State), SqlParam.Uuid("ab", p.ApprovedBy), SqlParam.Uuid("rb", p.ReleasedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static CashPaymentDto ReadPay(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), r.GetFieldValue<DateOnly>(4), r.GetNullableGuid(5), r.GetNullableGuid(6), r.GetString(7), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.GetString(10), r.GetString(11), r.GetNullableGuid(12), r.GetGuid(13), r.GetNullableGuid(14), r.GetNullableGuid(15), r.GetInt64(16));
}
