using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Governance;

[Capability("GRC-02")]
public sealed class SodExceptionAdministration(ITransactionRunner transactions, IGovernanceStore store,
    IIamAdministrationStore iam, IPermissionService permissions, IStepUpVerifier stepUp,
    IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<SodExceptionRecord>> ListAsync(Guid? afterId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return transactions.ReadAsync(async c =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(GovernancePermissions.SodExceptionView, c).ConfigureAwait(false);
            return await store.ListSodExceptionsAsync(afterId, limit, c).ConfigureAwait(false);
        }, ct);
    }

    public Task<SodExceptionRecord> CreateAsync(CreateSodExceptionCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (GovernanceCatalogs.IsHardBlock(cmd.RuleId))
            throw new ErpException(new ErpError("grc.sod_exception.hard_block_forbidden", ErrorKind.Forbidden, $"No exception for CC rule {cmd.RuleId}."));
        if (cmd.DurationDays is < 1 or > 90) throw Invalid("durationDays", "Duration 1..90 days.");
        if (string.IsNullOrWhiteSpace(cmd.CompensatingControl) || cmd.CompensatingControl.Trim().Length > 500) throw Invalid("compensatingControl", "Max 500.");
        if (string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Trim().Length > 500) throw Invalid("reason", "Max 500.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await iam.LockPolicyAsync(ct).ConfigureAwait(false);
            await permissions.RequireAsync(GovernancePermissions.SodExceptionCreate, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
                return await store.GetSodExceptionAsync(replay.ResourceId ?? Guid.Empty, ct).ConfigureAwait(false) ?? throw Missing("SoD exception");
            var member = await iam.GetMemberAsync(cmd.MembershipId, ct).ConfigureAwait(false) ?? throw Missing("membership");
            if (cmd.CompanyId is { } cid && !await iam.CompanyExistsAsync(cid, ct).ConfigureAwait(false)) throw Missing("company");
            var from = IamIntegrity.Normalize(cmd.EffectiveFrom ?? clock.UtcNow);
            var expires = IamIntegrity.Normalize(from.AddDays(cmd.DurationDays));
            var rec = new SodExceptionRecord(ids.NewId(), cmd.RuleId, member.Id, member.DisplayName, member.UserId, cmd.CompanyId, null,
                cmd.CompensatingControl.Trim(), cmd.Reason.Trim(), from, expires, "pending_approval", Actor, null, "", 1);
            rec = rec with { Checksum = GovernanceIntegrity.ExceptionHash(Tenant, rec) };
            await store.InsertSodExceptionAsync(rec, ct).ConfigureAwait(false);
            var saved = await store.GetSodExceptionAsync(rec.Id, ct).ConfigureAwait(false) ?? rec;
            await audit.WriteAsync(new AuditEntry("grc.sod_exception.created", "grc.sod_exception", saved.Id, "GRC-02", cmd.Reason.Trim(), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "grc.sod_exception", saved.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    public Task<SodExceptionRecord> ReviewAsync(ReviewIamChange cmd, bool revoke, Guid currentSessionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Trim().Length > 500) throw Invalid("reason", "Max 500.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await iam.LockPolicyAsync(ct).ConfigureAwait(false);
            await permissions.RequireAsync(GovernancePermissions.SodExceptionApprove, ct).ConfigureAwait(false);
            if (idempotency.Replay is not null)
                return await store.GetSodExceptionAsync(cmd.Id, ct).ConfigureAwait(false) ?? throw Missing("SoD exception");
            if (!revoke) await stepUp.RequireStepUpAsync(currentSessionId, "grc.sod_exception.approve", ct).ConfigureAwait(false);
            var cur = await store.GetSodExceptionAsync(cmd.Id, ct).ConfigureAwait(false) ?? throw Missing("SoD exception");
            if (cur.Version != cmd.Version) throw new ErpException(PlatformErrors.VersionMismatch());
            IamIntegrity.Verify(cur.Checksum, cmd.Checksum);
            if (!revoke)
            {
                if (cur.Status != "pending_approval" || GovernanceCatalogs.IsHardBlock(cur.RuleId)) throw Conflict();
                if (cur.RequestedBy == Actor || cur.MemberUserId == Actor)
                    throw new ErpException(new ErpError("grc.sod_exception.independent_required", ErrorKind.Forbidden, "Independent risk owner required."));
            }
            else if (cur.Status is not ("pending_approval" or "approved")) throw Conflict();
            await store.SetSodExceptionStateAsync(cur, revoke ? "revoked" : "approved", revoke ? null : Actor, cmd.Reason.Trim(), ct).ConfigureAwait(false);
            var updated = await store.GetSodExceptionAsync(cmd.Id, ct).ConfigureAwait(false) ?? cur with { Status = revoke ? "revoked" : "approved", Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("grc.sod_exception." + (revoke ? "revoked" : "approved"), "grc.sod_exception", updated.Id, "GRC-02", cmd.Reason.Trim(),
                Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(updated)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "grc.sod_exception", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, cancellationToken);
    }

    private Guid Tenant => scopes.Current.RequiredTenant.Value;
    private Guid Actor => scopes.Current.RequiredUser.Value;
    private void RequireTenantScope() { if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null) throw new ErpException(PlatformErrors.Forbidden("iam.tenant_scope")); _ = Actor; _ = Tenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "iam.input.invalid", m));
    private static ErpException Missing(string t) => new(PlatformErrors.NotFound(t));
    private static ErpException Conflict() => new(new ErpError("grc.sod_exception.conflict", ErrorKind.Conflict, "SoD exception conflict."));
}
