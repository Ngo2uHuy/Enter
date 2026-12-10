using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Operations;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Operations;

public sealed partial class OperationsStore
{
    private const string BrtSel = "SELECT id, backup_ref, pitr_target_at, checksum_sha256, status, requested_by, approved_by, executed_by, row_version FROM platform.ops_backup_restore WHERE tenant_id = @tenant ";
    public async Task<IReadOnlyList<OpsBackupRestoreDto>> ListBackupRestoresAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(BrtSel + "ORDER BY created_at DESC LIMIT @lim", ReadBrt, ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<OpsBackupRestoreDto?> GetBackupRestoreAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(BrtSel + "AND id = @id", ReadBrt, ct, T(new SqlParam("id", id)));
    public Task InsertBackupRestoreAsync(OpsBackupRestoreDto r, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.ops_backup_restore (tenant_id, id, backup_ref, pitr_target_at, checksum_sha256, status, requested_by) VALUES (@tenant, @id, @br, @pt, @cs, @s, @by)",
            ct, T(new SqlParam("id", r.Id), new SqlParam("br", r.BackupRef), new SqlParam("pt", r.PitrTargetAt, NpgsqlDbType.TimestampTz), new SqlParam("cs", r.ChecksumSha256), new SqlParam("s", r.Status), new SqlParam("by", r.RequestedBy)));
    public async Task UpdateBackupRestoreAsync(OpsBackupRestoreDto r, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE platform.ops_backup_restore SET status = @s, approved_by = @ab, executed_by = @eb, row_version = row_version + 1 WHERE tenant_id = @tenant AND id = @id AND row_version = @ver",
            ct, T(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("s", r.Status), new SqlParam("ab", r.ApprovedBy, NpgsqlDbType.Uuid), new SqlParam("eb", r.ExecutedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<OpsQuotaPolicyDto?> GetQuotaPolicyAsync(CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, rpm_limit, burst_limit, concurrency_limit, updated_by, row_version FROM platform.ops_quota_policy WHERE tenant_id = @tenant",
            r => new OpsQuotaPolicyDto(r.GetGuid(0), r.GetInt64(1), r.GetInt64(2), r.GetInt64(3), r.GetGuid(4), r.GetInt64(5)), ct, T());
    public Task UpsertQuotaPolicyAsync(OpsQuotaPolicyDto q, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.ops_quota_policy (tenant_id, id, rpm_limit, burst_limit, concurrency_limit, updated_by) VALUES (@tenant, @id, @rpm, @b, @c, @by) ON CONFLICT (tenant_id) DO UPDATE SET rpm_limit = EXCLUDED.rpm_limit, burst_limit = EXCLUDED.burst_limit, concurrency_limit = EXCLUDED.concurrency_limit, updated_by = EXCLUDED.updated_by, updated_at = now(), row_version = platform.ops_quota_policy.row_version + 1",
            ct, T(new SqlParam("id", q.Id), new SqlParam("rpm", q.RpmLimit), new SqlParam("b", q.BurstLimit), new SqlParam("c", q.ConcurrencyLimit), new SqlParam("by", q.UpdatedBy)));

    private static OpsBackupRestoreDto ReadBrt(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetFieldValue<DateTimeOffset>(2), r.GetString(3), r.GetString(4), r.GetGuid(5), r.GetNullableGuid(6), r.GetNullableGuid(7), r.GetInt64(8));
}
