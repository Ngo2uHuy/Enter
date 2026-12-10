using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Receivables.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Receivables;

public sealed partial class ArStore
{
    private const string RcptSel = "SELECT id, ledger_id, party_id, receipt_number, receipt_date, currency_code, exchange_rate, amount, unapplied_amount, payment_discount, state, journal_id, created_by, row_version FROM receivables.customer_receipt WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<CustomerReceiptDto>> ListReceiptsAsync(Guid? partyId, int limit, CancellationToken ct)
        => await db.QueryAsync(RcptSel + "AND (@pid::uuid IS NULL OR party_id = @pid) ORDER BY receipt_date DESC LIMIT @lim", ReadRcpt, ct, C(SqlParam.Uuid("pid", partyId), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CustomerReceiptDto?> GetReceiptAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(RcptSel + "AND id = @id", ReadRcpt, ct, C(new SqlParam("id", id)));
    public Task InsertReceiptAsync(CustomerReceiptDto r, decimal amt, decimal rate, decimal disc, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO receivables.customer_receipt (tenant_id, company_id, id, ledger_id, party_id, receipt_date, currency_code, exchange_rate, amount, unapplied_amount, payment_discount, state, created_by) VALUES (@tenant, @company, @id, @lid, @pid, @dt, @cur, @rt, @amt, @amt, @d, 'posted', @by)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("lid", r.LedgerId), new SqlParam("pid", r.PartyId), new SqlParam("dt", r.ReceiptDate, NpgsqlDbType.Date), new SqlParam("cur", r.CurrencyCode), new SqlParam("rt", rate), new SqlParam("amt", amt), new SqlParam("d", disc), new SqlParam("by", r.CreatedBy)));
    public async Task UpdateReceiptAsync(CustomerReceiptDto r, decimal unapplied, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE receivables.customer_receipt SET unapplied_amount = @ua, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("ua", unapplied))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static CustomerReceiptDto ReadRcpt(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetFieldValue<DateOnly>(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), r.GetString(10), r.GetNullableGuid(11), r.GetGuid(12), r.GetInt64(13));
}
