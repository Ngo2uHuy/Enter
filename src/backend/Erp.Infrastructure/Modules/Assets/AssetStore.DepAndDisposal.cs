using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Assets.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Assets;

public sealed partial class AssetStore
{
    private const string DepSel = "SELECT id, asset_id, fiscal_period_id, period_key, depreciation_amount, status, journal_id, row_version FROM assets.depreciation_run WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<DepreciationRunDto>> ListDepRunsAsync(Guid? assetId, int limit, CancellationToken ct)
        => await db.QueryAsync(DepSel + "AND (@aid::uuid IS NULL OR asset_id = @aid) ORDER BY created_at DESC LIMIT @lim", ReadDep, ct, C(SqlParam.Uuid("aid", assetId), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<DepreciationRunDto?> FindDepRunAsync(Guid assetId, string periodKey, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(DepSel + "AND asset_id = @aid AND period_key = @pk", ReadDep, ct, C(new SqlParam("aid", assetId), new SqlParam("pk", periodKey)));
    public Task InsertDepRunAsync(DepreciationRunDto r, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO assets.depreciation_run (tenant_id, company_id, id, asset_id, fiscal_period_id, period_key, depreciation_amount, status, journal_id, created_by, posted_by) VALUES (@tenant, @company, @id, @aid, @fpid, @pk, @amt, @st, @jid, @by, @by)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("aid", r.AssetId), new SqlParam("fpid", r.FiscalPeriodId), new SqlParam("pk", r.PeriodKey), new SqlParam("amt", amt), new SqlParam("st", r.Status), SqlParam.Uuid("jid", r.JournalId), new SqlParam("by", scopes.Current.RequiredUser.Value)));

    private const string DispSel = "SELECT id, asset_id, disposal_date, disposal_kind, proceeds_amount, disposal_cost, nbv_at_disposal, gain_loss, related_party, status, journal_id, created_by, approved_by, row_version FROM assets.asset_disposal WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<AssetDisposalDto>> ListDisposalsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(DispSel + "ORDER BY disposal_date DESC LIMIT @lim", ReadDisp, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<AssetDisposalDto?> GetDisposalAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(DispSel + "AND id = @id", ReadDisp, ct, C(new SqlParam("id", id)));
    public Task InsertDisposalAsync(AssetDisposalDto d, decimal proceeds, decimal cost, decimal nbv, decimal gainLoss, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO assets.asset_disposal (tenant_id, company_id, id, asset_id, disposal_date, disposal_kind, proceeds_amount, disposal_cost, nbv_at_disposal, gain_loss, related_party, status, journal_id, created_by) VALUES (@tenant, @company, @id, @aid, @dt, @k, @pr, @dc, @nbv, @gl, @rp, 'draft', @jid, @by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("aid", d.AssetId), new SqlParam("dt", d.DisposalDate, NpgsqlDbType.Date), new SqlParam("k", d.DisposalKind), new SqlParam("pr", proceeds), new SqlParam("dc", cost), new SqlParam("nbv", nbv), new SqlParam("gl", gainLoss), new SqlParam("rp", d.RelatedParty), SqlParam.Uuid("jid", d.JournalId), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateDisposalAsync(AssetDisposalDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE assets.asset_disposal SET status = @st, approved_by = @ab, journal_id = @jid, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy), SqlParam.Uuid("jid", d.JournalId))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static DepreciationRunDto ReadDep(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetNullableGuid(6), r.GetInt64(7));
    private static AssetDisposalDto ReadDisp(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetFieldValue<DateOnly>(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetBoolean(8), r.GetString(9), r.GetNullableGuid(10), r.GetGuid(11), r.GetNullableGuid(12), r.GetInt64(13));
}