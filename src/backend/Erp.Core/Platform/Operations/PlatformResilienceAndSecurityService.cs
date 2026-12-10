using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Operations;

[Capability("OPS-06")]
[Capability("OPS-08")]
public sealed class PlatformResilienceAndSecurityService(ITransactionRunner tx, IOperationsStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<OpsFailoverDrillDto>> ListFailoverDrillsAsync(int limit, CancellationToken ct)
        => ReadAsync(OperationsPermissions.FailoverRequest, c => store.ListFailoverDrillsAsync(Math.Clamp(limit, 1, 100), c), ct);
    public Task<IReadOnlyList<OpsSecurityEvidenceDto>> ListSecurityEvidenceAsync(int limit, CancellationToken ct)
        => ReadAsync(OperationsPermissions.SecurityScanView, c => store.ListSecurityEvidenceAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<OpsFailoverDrillDto> RequestFailoverAsync(string cellId, string targetRegion, string mode, long rpoSec, long rtoSec, CancellationToken ct0)
    {
        if (mode is not ("ha_sync_az" or "dr_region") || rpoSec < 0 || rtoSec <= 0) throw Bad("mode", "Invalid.");
        return tx.ExecuteAsync(async ct =>
        {
            _ = scopes.Current.RequiredTenant;
            await perms.RequireAsync(OperationsPermissions.FailoverRequest, ct).ConfigureAwait(false);
            var id = ids.NewId();
            var dto = new OpsFailoverDrillDto(id, Txt(cellId, "cellId", 64), Txt(targetRegion, "targetRegion", 64), mode, rpoSec, rtoSec, $"fence-{id:N}"[..20], "requested", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertFailoverDrillAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ops.failover.requested", "ops.failover_drill", id, "OPS-06", $"{cellId}->{targetRegion}"), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "ops.failover_drill", id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<OpsFailoverDrillDto> ApproveFailoverAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        _ = scopes.Current.RequiredTenant;
        await perms.RequireAsync(OperationsPermissions.FailoverApprove, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetFailoverDrillAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("failover drill"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.RequestedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required for failover (OPS-06)."));
        var next = cur with { Status = "approved", ApprovedBy = actor };
        await store.UpdateFailoverDrillAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetFailoverDrillAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("ops.failover.approved", "ops.failover_drill", id, "OPS-06", cur.FencingToken), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "ops.failover_drill", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);

    public Task<OpsSecurityEvidenceDto> ApproveSecurityExceptionAsync(Guid id, long ver, string reason, int validDays, CancellationToken ct0)
    {
        if (validDays is < 1 or > 30) throw Bad("validDays", "1..30.");
        var r = Txt(reason, "reason", 300);
        return tx.ExecuteAsync(async ct =>
        {
            _ = scopes.Current.RequiredTenant;
            await perms.RequireAsync(OperationsPermissions.SecurityExceptionApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetSecurityEvidenceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("security evidence"));
            if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.RecordedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent security owner required (OPS-08)."));
            var next = cur with { Status = "exception_approved", ExceptionReason = r, ExceptionExpiresAt = clock.UtcNow.AddDays(validDays), ApprovedBy = actor };
            await store.UpdateSecurityEvidenceAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetSecurityEvidenceAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ops.security.exception_approved", "ops.security_evidence", id, "OPS-08", r), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(200, "ops.security_evidence", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);
    }

    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => tx.ReadAsync(async c => { _ = scopes.Current.RequiredTenant; await perms.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Txt(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Bad(f, $"1..{max}.") : v.Trim();
    private static ErpException Bad(string f, string m) => new(PlatformErrors.InvalidField(f, "ops.input.invalid", m));
}
