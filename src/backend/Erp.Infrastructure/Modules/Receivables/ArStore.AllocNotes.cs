using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Receivables.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Receivables;

public sealed partial class ArStore
{
    private const string NoteSel = "SELECT id, ledger_id, original_invoice_id, note_kind, note_date, amount, tax_amount, reason, state, journal_id, created_by, approved_by, row_version FROM receivables.customer_note WHERE tenant_id = @tenant AND company_id = @company ";

    public Task InsertAllocationAsync(ReceiptAllocationDto a, decimal amt, decimal disc, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO receivables.receipt_allocation (tenant_id, company_id, id, receipt_id, invoice_id, allocation_date, allocated_amount, discount_amount, status, created_by) VALUES (@tenant, @company, @id, @rid, @iid, @dt, @amt, @d, 'active', @by)",
            ct, C(new SqlParam("id", a.Id), new SqlParam("rid", a.ReceiptId), new SqlParam("iid", a.InvoiceId), new SqlParam("dt", a.AllocationDate, NpgsqlDbType.Date), new SqlParam("amt", amt), new SqlParam("d", disc), new SqlParam("by", scopes.Current.RequiredUser.Value)));

    public async Task<IReadOnlyList<ReceiptAllocationDto>> ListAllocationsForPartyAsync(Guid partyId, CancellationToken ct)
        => await db.QueryAsync("SELECT a.id, a.receipt_id, a.invoice_id, a.allocation_date, a.allocated_amount, a.discount_amount, a.status, a.row_version FROM receivables.receipt_allocation a JOIN receivables.customer_invoice i ON i.tenant_id = a.tenant_id AND i.company_id = a.company_id AND i.id = a.invoice_id WHERE a.tenant_id = @tenant AND a.company_id = @company AND i.party_id = @pid",
            r => new ReceiptAllocationDto(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetFieldValue<DateOnly>(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetInt64(7)), ct, C(new SqlParam("pid", partyId))).ConfigureAwait(false);

    public async Task<IReadOnlyList<CustomerNoteDto>> ListNotesAsync(Guid? invoiceId, int limit, CancellationToken ct)
        => await db.QueryAsync(NoteSel + "AND (@iid::uuid IS NULL OR original_invoice_id = @iid) ORDER BY note_date DESC LIMIT @lim", ReadNote, ct, C(SqlParam.Uuid("iid", invoiceId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<CustomerNoteDto?> GetNoteAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(NoteSel + "AND id = @id", ReadNote, ct, C(new SqlParam("id", id)));

    public Task InsertNoteAsync(CustomerNoteDto n, decimal amt, decimal tax, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO receivables.customer_note (tenant_id, company_id, id, ledger_id, original_invoice_id, note_kind, note_date, amount, tax_amount, reason, state, created_by) VALUES (@tenant, @company, @id, @lid, @oid, @nk, @dt, @amt, @tax, @rsn, 'draft', @by)",
            ct, C(new SqlParam("id", n.Id), new SqlParam("lid", n.LedgerId), new SqlParam("oid", n.OriginalInvoiceId), new SqlParam("nk", n.NoteKind), new SqlParam("dt", n.NoteDate, NpgsqlDbType.Date), new SqlParam("amt", amt), new SqlParam("tax", tax), new SqlParam("rsn", n.Reason), new SqlParam("by", n.CreatedBy)));

    public async Task UpdateNoteAsync(CustomerNoteDto n, CancellationToken ct)
    {
        var c = await db.ExecuteAsync("UPDATE receivables.customer_note SET state = @st, approved_by = @ab, journal_id = @jid, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", n.Id), new SqlParam("ver", n.Version), new SqlParam("st", n.State), SqlParam.Uuid("ab", n.ApprovedBy), SqlParam.Uuid("jid", n.JournalId))).ConfigureAwait(false);
        if (c != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static CustomerNoteDto ReadNote(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), r.GetFieldValue<DateOnly>(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetString(8), r.GetNullableGuid(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
}
