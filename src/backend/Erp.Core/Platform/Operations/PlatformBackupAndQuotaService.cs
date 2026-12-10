using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Operations;

[Capability("OPS-02")]
[Capability("OPS-03")]
[Capability("OPS-04")]
[Capability("OPS-05")]
public sealed class PlatformBackupAndQuotaService(ITransactionRunner tx, IOperationsStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<OpsAlertRuleDto>> ListAlertsAsync(int limit, CancellationToken ct)
        => ReadAsync(OperationsPermissions.ObservabilityView, c => store.ListAlertRulesAsync(Math.Clamp(limit, 1, 100), c), ct);
    public Task<IReadOnlyList<OpsBackupRestoreDto>> ListRestoresAsync(int limit, CancellationToken ct)
        => ReadAsync(OperationsPermissions.BackupView, c => store.ListBackupRestoresAsync(Math.Clamp(limit, 1, 100), c), ct);
    public Task<OpsQuotaPolicyDto?> GetQuotaAsync(CancellationToken ct)
        => ReadAsync(OperationsPermissions.QuotaView, store.GetQuotaPolicyAsync, ct);
    public Task<IReadOnlyList<JobSummaryDto>> ListJobsAsync(int limit, CancellationToken ct)
        => ReadAsync(OperationsPermissions.JobView, c => store.ListJobsAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<OpsBackupRestoreDto> RequestRestoreAsync(string backupRef, DateTimeOffset pitrTarget, string checksum, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        _ = scopes.Current.RequiredTenant;
        await perms.RequireAsync(OperationsPermissions.RestoreRequest, ct).ConfigureAwait(false);
        var dto = new OpsBackupRestoreDto(ids.NewId(), Txt(backupRef, "backupRef", 128), pitrTarget, Txt(checksum, "checksumSha256", 128), "requested", scopes.Current.RequiredUser.Value, null, null, 1);
        await store.InsertBackupRestoreAsync(dto, ct).ConfigureAwait(false);
        await audit.WriteAsync(new AuditEntry("ops.restore.requested", "ops.backup_restore", dto.Id, "OPS-03", dto.BackupRef), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(201, "ops.backup_restore", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
        return dto;
    }, ct0);

    public Task<OpsBackupRestoreDto> ApproveRestoreAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        _ = scopes.Current.RequiredTenant;
        await perms.RequireAsync(OperationsPermissions.RestoreApprove, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetBackupRestoreAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("restore request"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.RequestedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Two-person approval required for restore (OPS-03)."));
        var next = cur with { Status = "approved", ApprovedBy = actor };
        await store.UpdateBackupRestoreAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetBackupRestoreAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("ops.restore.approved", "ops.backup_restore", id, "OPS-03", cur.BackupRef), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "ops.backup_restore", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);

    public Task<OpsQuotaPolicyDto> ConfigureQuotaAsync(long rpm, long burst, long conc, CancellationToken ct0)
    {
        if (rpm <= 0 || burst <= 0 || conc <= 0) throw Bad("rpmLimit", "> 0.");
        return tx.ExecuteAsync(async ct =>
        {
            _ = scopes.Current.RequiredTenant;
            await perms.RequireAsync(OperationsPermissions.QuotaConfigure, ct).ConfigureAwait(false);
            var cur = await store.GetQuotaPolicyAsync(ct).ConfigureAwait(false);
            var dto = new OpsQuotaPolicyDto(cur?.Id ?? ids.NewId(), rpm, burst, conc, scopes.Current.RequiredUser.Value, (cur?.Version ?? 0) + 1);
            await store.UpsertQuotaPolicyAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ops.quota.configured", "ops.quota", dto.Id, "OPS-04", $"rpm={rpm}"), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(200, "ops.quota", dto.Id, dto.Version, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => tx.ReadAsync(async c => { _ = scopes.Current.RequiredTenant; await perms.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Txt(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Bad(f, $"1..{max}.") : v.Trim();
    private static ErpException Bad(string f, string m) => new(PlatformErrors.InvalidField(f, "ops.input.invalid", m));
}
