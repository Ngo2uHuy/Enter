using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Operations;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Operations;

public sealed partial class OperationsStore
{
    private const string FoSel = "SELECT id, cell_id, target_region, mode, rpo_target_sec, rto_target_sec, fencing_token, status, requested_by, approved_by, row_version FROM platform.ops_failover_drill WHERE tenant_id = @tenant ";
    public async Task<IReadOnlyList<OpsFailoverDrillDto>> ListFailoverDrillsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(FoSel + "ORDER BY created_at DESC LIMIT @lim", ReadFo, ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<OpsFailoverDrillDto?> GetFailoverDrillAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(FoSel + "AND id = @id", ReadFo, ct, T(new SqlParam("id", id)));
    public Task InsertFailoverDrillAsync(OpsFailoverDrillDto d, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.ops_failover_drill (tenant_id, id, cell_id, target_region, mode, rpo_target_sec, rto_target_sec, fencing_token, status, requested_by) VALUES (@tenant, @id, @ci, @tr, @md, @rpo, @rto, @ft, @s, @by)",
            ct, T(new SqlParam("id", d.Id), new SqlParam("ci", d.CellId), new SqlParam("tr", d.TargetRegion), new SqlParam("md", d.Mode), new SqlParam("rpo", d.RpoTargetSec), new SqlParam("rto", d.RtoTargetSec), new SqlParam("ft", d.FencingToken), new SqlParam("s", d.Status), new SqlParam("by", d.RequestedBy)));
    public async Task UpdateFailoverDrillAsync(OpsFailoverDrillDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE platform.ops_failover_drill SET status = @s, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND id = @id AND row_version = @ver",
            ct, T(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("s", d.Status), new SqlParam("ab", d.ApprovedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private const string SecSel = "SELECT id, artifact_kind, artifact_ref, blocker_count, exception_reason, exception_expires_at, status, recorded_by, approved_by, row_version FROM platform.ops_security_evidence WHERE tenant_id = @tenant ";
    public async Task<IReadOnlyList<OpsSecurityEvidenceDto>> ListSecurityEvidenceAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(SecSel + "ORDER BY created_at DESC LIMIT @lim", ReadSec, ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<OpsSecurityEvidenceDto?> GetSecurityEvidenceAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(SecSel + "AND id = @id", ReadSec, ct, T(new SqlParam("id", id)));
    public Task InsertSecurityEvidenceAsync(OpsSecurityEvidenceDto e, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.ops_security_evidence (tenant_id, id, artifact_kind, artifact_ref, blocker_count, status, recorded_by) VALUES (@tenant, @id, @ak, @ar, @bc, @s, @by)",
            ct, T(new SqlParam("id", e.Id), new SqlParam("ak", e.ArtifactKind), new SqlParam("ar", e.ArtifactRef), new SqlParam("bc", e.BlockerCount), new SqlParam("s", e.Status), new SqlParam("by", e.RecordedBy)));
    public async Task UpdateSecurityEvidenceAsync(OpsSecurityEvidenceDto e, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE platform.ops_security_evidence SET status = @s, exception_reason = @er, exception_expires_at = @ee, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND id = @id AND row_version = @ver",
            ct, T(new SqlParam("id", e.Id), new SqlParam("ver", e.Version), new SqlParam("s", e.Status), new SqlParam("er", e.ExceptionReason), new SqlParam("ee", e.ExceptionExpiresAt, NpgsqlDbType.TimestampTz), new SqlParam("ab", e.ApprovedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static OpsFailoverDrillDto ReadFo(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt64(4), r.GetInt64(5), r.GetString(6), r.GetString(7), r.GetGuid(8), r.GetNullableGuid(9), r.GetInt64(10));
    private static OpsSecurityEvidenceDto ReadSec(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt64(3), r.GetNullableString(4), r.IsDBNull(5) ? null : r.GetFieldValue<DateTimeOffset>(5), r.GetString(6), r.GetGuid(7), r.GetNullableGuid(8), r.GetInt64(9));
}
