using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Assets.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Assets;

public sealed partial class AssetStore
{
    private const string PrepSel = "SELECT id, ledger_id, code, name, item_kind, custodian_user_id, location_name, start_date, total_amount, allocated_amount, total_periods, allocated_periods, currency_code, status, created_by, approved_by, row_version FROM assets.prepaid_tool_item WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<PrepaidToolItemDto>> ListPrepaidItemsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(PrepSel + "ORDER BY code LIMIT @lim", ReadPrep, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<PrepaidToolItemDto?> GetPrepaidItemAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(PrepSel + "AND id = @id", ReadPrep, ct, C(new SqlParam("id", id)));
    public Task InsertPrepaidItemAsync(PrepaidToolItemDto p, decimal total, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO assets.prepaid_tool_item (tenant_id, company_id, id, ledger_id, code, name, item_kind, custodian_user_id, location_name, start_date, total_amount, allocated_amount, total_periods, allocated_periods, currency_code, status, created_by) VALUES (@tenant, @company, @id, @lid, @c, @n, @k, @cu, @loc, @sd, @tot, 0, @tp, 0, @cur, @st, @by)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("lid", p.LedgerId), new SqlParam("c", p.Code), new SqlParam("n", p.Name), new SqlParam("k", p.ItemKind), SqlParam.Uuid("cu", p.CustodianUserId), SqlParam.Text("loc", p.LocationName), new SqlParam("sd", p.StartDate, NpgsqlDbType.Date), new SqlParam("tot", total), new SqlParam("tp", (long)p.TotalPeriods), new SqlParam("cur", p.CurrencyCode), new SqlParam("st", p.Status), new SqlParam("by", p.CreatedBy)));
    public async Task UpdatePrepaidItemAsync(PrepaidToolItemDto p, decimal allocated, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE assets.prepaid_tool_item SET allocated_amount = @aa, allocated_periods = @ap, status = @st, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("aa", allocated), new SqlParam("ap", (long)p.AllocatedPeriods), new SqlParam("st", p.Status), SqlParam.Uuid("ab", p.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static PrepaidToolItemDto ReadPrep(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetNullableGuid(5), r.GetNullableString(6), r.GetFieldValue<DateOnly>(7), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), (int)r.GetInt64(10), (int)r.GetInt64(11), r.GetString(12), r.GetString(13), r.GetGuid(14), r.GetNullableGuid(15), r.GetInt64(16));
}