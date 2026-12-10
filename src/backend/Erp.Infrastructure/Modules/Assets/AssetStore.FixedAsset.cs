using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Assets.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Assets;

public sealed partial class AssetStore
{
    private const string FaSel = "SELECT id, ledger_id, asset_code, name, asset_group, policy_id, source_invoice_id, custodian_user_id, location_name, capitalization_date, original_cost, residual_value, accumulated_depreciation, useful_life_months, currency_code, status, created_by, approved_by, row_version FROM assets.fixed_asset WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<FixedAssetDto>> ListAssetsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(FaSel + "ORDER BY asset_code LIMIT @lim", ReadAsset, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<FixedAssetDto?> GetAssetAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(FaSel + "AND id = @id", ReadAsset, ct, C(new SqlParam("id", id)));
    public Task InsertAssetAsync(FixedAssetDto a, decimal cost, decimal residual, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO assets.fixed_asset (tenant_id, company_id, id, ledger_id, asset_code, name, asset_group, policy_id, source_invoice_id, custodian_user_id, location_name, capitalization_date, original_cost, residual_value, accumulated_depreciation, useful_life_months, currency_code, status, created_by) VALUES (@tenant, @company, @id, @lid, @c, @n, @grp, @pid, @inv, @cu, @loc, @cd, @oc, @rv, 0, @l, @cur, 'draft', @by)",
            ct, C(new SqlParam("id", a.Id), new SqlParam("lid", a.LedgerId), new SqlParam("c", a.AssetCode), new SqlParam("n", a.Name), new SqlParam("grp", a.AssetGroup), new SqlParam("pid", a.PolicyId), SqlParam.Uuid("inv", a.SourceInvoiceId), SqlParam.Uuid("cu", a.CustodianUserId), SqlParam.Text("loc", a.LocationName), new SqlParam("cd", a.CapitalizationDate, NpgsqlDbType.Date), new SqlParam("oc", cost), new SqlParam("rv", residual), new SqlParam("l", (long)a.UsefulLifeMonths), new SqlParam("cur", a.CurrencyCode), new SqlParam("by", a.CreatedBy)));
    public async Task UpdateAssetAsync(FixedAssetDto a, decimal accumulated, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE assets.fixed_asset SET custodian_user_id = @cu, location_name = @loc, accumulated_depreciation = @acc, status = @st, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", a.Id), new SqlParam("ver", a.Version), SqlParam.Uuid("cu", a.CustodianUserId), SqlParam.Text("loc", a.LocationName), new SqlParam("acc", accumulated), new SqlParam("st", a.Status), SqlParam.Uuid("ab", a.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static FixedAssetDto ReadAsset(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetGuid(5), r.GetNullableGuid(6), r.GetNullableGuid(7), r.GetNullableString(8), r.GetFieldValue<DateOnly>(9), DecimalText.Format(r.GetDecimal(10)), DecimalText.Format(r.GetDecimal(11)), DecimalText.Format(r.GetDecimal(12)), (int)r.GetInt64(13), r.GetString(14), r.GetString(15), r.GetGuid(16), r.GetNullableGuid(17), r.GetInt64(18));
}