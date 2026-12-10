using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Payables.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Payables;

public sealed partial class ApStore
{
    private const string NoteSel = "SELECT id, ledger_id, original_invoice_id, note_kind, note_date, amount, tax_amount, reason, state, journal_id, created_by, approved_by, row_version FROM payables.supplier_note WHERE tenant_id = @tenant AND company_id = @company ";
    private const string AdvSel = "SELECT id, ledger_id, employee_user_id, advance_date, due_date, currency_code, amount, settled_amount, purpose, state, journal_id, created_by, approved_by, row_version FROM payables.employee_advance WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<SupplierNoteDto>> ListNotesAsync(Guid? invoiceId, int limit, CancellationToken ct)
        => await db.QueryAsync(NoteSel + "AND (@iid::uuid IS NULL OR original_invoice_id = @iid) ORDER BY note_date DESC LIMIT @lim", ReadNote, ct, C(SqlParam.Uuid("iid", invoiceId), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<SupplierNoteDto?> GetNoteAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(NoteSel + "AND id = @id", ReadNote, ct, C(new SqlParam("id", id)));
    public Task InsertNoteAsync(SupplierNoteDto n, decimal amt, decimal tax, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payables.supplier_note (tenant_id, company_id, id, ledger_id, original_invoice_id, note_kind, note_date, amount, tax_amount, reason, state, created_by) VALUES (@tenant, @company, @id, @lid, @oid, @nk, @dt, @amt, @tax, @rsn, 'draft', @by)",
            ct, C(new SqlParam("id", n.Id), new SqlParam("lid", n.LedgerId), new SqlParam("oid", n.OriginalInvoiceId), new SqlParam("nk", n.NoteKind), new SqlParam("dt", n.NoteDate, NpgsqlDbType.Date), new SqlParam("amt", amt), new SqlParam("tax", tax), new SqlParam("rsn", n.Reason), new SqlParam("by", n.CreatedBy)));
    public async Task UpdateNoteAsync(SupplierNoteDto n, CancellationToken ct)
    {
        var c = await db.ExecuteAsync("UPDATE payables.supplier_note SET state = @st, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", n.Id), new SqlParam("ver", n.Version), new SqlParam("st", n.State), SqlParam.Uuid("ab", n.ApprovedBy))).ConfigureAwait(false);
        if (c != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<EmployeeAdvanceDto>> ListAdvancesAsync(Guid? empId, int limit, CancellationToken ct)
        => await db.QueryAsync(AdvSel + "AND (@eid::uuid IS NULL OR employee_user_id = @eid) ORDER BY advance_date DESC LIMIT @lim", ReadAdv, ct, C(SqlParam.Uuid("eid", empId), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<EmployeeAdvanceDto?> GetAdvanceAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(AdvSel + "AND id = @id", ReadAdv, ct, C(new SqlParam("id", id)));
    public async Task<bool> HasOverdueUnsettledAdvanceAsync(Guid empId, DateOnly asOf, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM payables.employee_advance WHERE tenant_id = @tenant AND company_id = @company AND employee_user_id = @eid AND state IN ('approved', 'posted') AND settled_amount < amount AND due_date < @dt)", r => r.GetBoolean(0), ct, C(new SqlParam("eid", empId), new SqlParam("dt", asOf, NpgsqlDbType.Date))).ConfigureAwait(false);
    public Task InsertAdvanceAsync(EmployeeAdvanceDto a, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payables.employee_advance (tenant_id, company_id, id, ledger_id, employee_user_id, advance_date, due_date, currency_code, amount, settled_amount, purpose, state, created_by) VALUES (@tenant, @company, @id, @lid, @eid, @dt, @dd, @cur, @amt, 0, @p, 'draft', @by)",
            ct, C(new SqlParam("id", a.Id), new SqlParam("lid", a.LedgerId), new SqlParam("eid", a.EmployeeUserId), new SqlParam("dt", a.AdvanceDate, NpgsqlDbType.Date), new SqlParam("dd", a.DueDate, NpgsqlDbType.Date), new SqlParam("cur", a.CurrencyCode), new SqlParam("amt", amt), new SqlParam("p", a.Purpose), new SqlParam("by", a.CreatedBy)));
    public async Task UpdateAdvanceAsync(EmployeeAdvanceDto a, decimal settled, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE payables.employee_advance SET state = @st, approved_by = @ab, settled_amount = @sa, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", a.Id), new SqlParam("ver", a.Version), new SqlParam("st", a.State), SqlParam.Uuid("ab", a.ApprovedBy), new SqlParam("sa", settled))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static SupplierNoteDto ReadNote(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), r.GetFieldValue<DateOnly>(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetString(8), r.GetNullableGuid(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
    private static EmployeeAdvanceDto ReadAdv(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetFieldValue<DateOnly>(3), r.GetFieldValue<DateOnly>(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetString(8), r.GetString(9), r.GetNullableGuid(10), r.GetGuid(11), r.GetNullableGuid(12), r.GetInt64(13));
}
