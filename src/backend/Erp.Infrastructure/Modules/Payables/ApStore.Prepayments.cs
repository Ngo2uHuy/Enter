using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Payables.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Payables;

public sealed partial class ApStore
{
    private const string PrepSel = "SELECT id, ledger_id, party_id, prepayment_date, currency_code, amount, remaining_amount, state, journal_id, created_by, approved_by, row_version FROM payables.supplier_prepayment WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<SupplierPrepaymentDto>> ListPrepaymentsAsync(Guid? partyId, int limit, CancellationToken ct)
        => await db.QueryAsync(PrepSel + "AND (@pid::uuid IS NULL OR party_id = @pid) ORDER BY prepayment_date DESC LIMIT @lim", ReadPrep, ct, C(SqlParam.Uuid("pid", partyId), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<SupplierPrepaymentDto?> GetPrepaymentAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(PrepSel + "AND id = @id", ReadPrep, ct, C(new SqlParam("id", id)));
    public Task InsertPrepaymentAsync(SupplierPrepaymentDto p, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payables.supplier_prepayment (tenant_id, company_id, id, ledger_id, party_id, prepayment_date, currency_code, amount, remaining_amount, state, created_by) VALUES (@tenant, @company, @id, @lid, @pid, @dt, @cur, @amt, @amt, 'draft', @by)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("lid", p.LedgerId), new SqlParam("pid", p.PartyId), new SqlParam("dt", p.PrepaymentDate, NpgsqlDbType.Date), new SqlParam("cur", p.CurrencyCode), new SqlParam("amt", amt), new SqlParam("by", p.CreatedBy)));
    public async Task UpdatePrepaymentAsync(SupplierPrepaymentDto p, decimal rem, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE payables.supplier_prepayment SET remaining_amount = @rem, state = @st, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("rem", rem), new SqlParam("st", p.State))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static SupplierPrepaymentDto ReadPrep(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetFieldValue<DateOnly>(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetNullableGuid(8), r.GetGuid(9), r.GetNullableGuid(10), r.GetInt64(11));
}
