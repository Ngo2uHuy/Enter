using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Identity;

[Capability("IAM-01")]
[Capability("CFG-07")]
public sealed class AuthPolicyAdministration(ITransactionRunner transactions, IAuthPolicyStore store,
    IIamAdministrationStore iam, IPermissionService permissions, IStepUpVerifier stepUp,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IOutboxWriter outbox,
    IdempotencyCompletion idempotency)
{
    public Task<AuthPolicy> GetAsync(CancellationToken cancellationToken)
        => transactions.ReadAsync(async ct =>
        {
            RequireTenantScope();
            if (!await permissions.HasAsync(IamPermissions.AuthPolicyConfigure, ct).ConfigureAwait(false))
                await permissions.RequireAsync(IamPermissions.SessionView, ct).ConfigureAwait(false);
            return await store.GetPolicyAsync(ct).ConfigureAwait(false);
        }, cancellationToken);

    public Task<IReadOnlyList<AuthPolicyChange>> ChangesAsync(long? beforeRevision, int limit, CancellationToken cancellationToken)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit từ 1..100.");
        if (beforeRevision is <= 0) throw Invalid("cursor", "Cursor phải là revision dương.");
        return transactions.ReadAsync(async ct =>
        {
            RequireTenantScope();
            if (!await permissions.HasAsync(IamPermissions.AuthPolicyConfigure, ct).ConfigureAwait(false))
                await permissions.RequireAsync(IamPermissions.SessionView, ct).ConfigureAwait(false);
            return await store.ListChangesAsync(beforeRevision, limit, ct).ConfigureAwait(false);
        }, cancellationToken);
    }

    public Task<AuthPolicyResult> SaveAsync(SaveAuthPolicy command, Guid currentSessionId, CancellationToken cancellationToken)
    {
        AuthPolicyIntegrity.Validate(command);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await iam.LockPolicyAsync(ct).ConfigureAwait(false);
            await permissions.RequireAsync(IamPermissions.AuthPolicyConfigure, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay) return await ReplayAsync(replay, ct).ConfigureAwait(false);
            await stepUp.RequireStepUpAsync(currentSessionId, "iam.auth_policy.configure", ct).ConfigureAwait(false);

            var current = await store.GetPolicyAsync(ct).ConfigureAwait(false);
            if (current.Version != command.Version) throw new ErpException(PlatformErrors.VersionMismatch());
            var relaxation = AuthPolicyIntegrity.IsRelaxation(current, command);
            var change = new AuthPolicyChange(ids.NewId(), checked(Math.Max(current.LastRevision, current.PolicyVersion) + 1),
                current.PolicyVersion, command.RequireMfaAdminFinance, command.RequireMfaAllUsers,
                command.StepUpMaxAgeMinutes, command.SessionIdleMinutes, command.SessionAbsoluteHours,
                relaxation, relaxation ? "pending_approval" : "active", Actor, null, "", command.Reason.Trim());
            change = change with { Checksum = AuthPolicyIntegrity.ChangeHash(Tenant, change) };
            await store.InsertChangeAsync(current, change, ct).ConfigureAwait(false);
            if (!relaxation) await store.ApplyChangeAsync(current, change, ct).ConfigureAwait(false);

            var updated = await store.GetPolicyAsync(ct).ConfigureAwait(false);
            await RecordAsync("auth_policy." + (relaxation ? "proposed" : "changed"), change.Id, updated.Version,
                Snapshot(updated, change), command.Reason, ct, Snapshot(current, null)).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "iam.auth_policy_revision", change.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return new AuthPolicyResult(updated, change);
        }, cancellationToken);
    }

    public Task<AuthPolicyResult> ApproveAsync(ReviewIamChange command, Guid currentSessionId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 500)
            throw Invalid("reason", "Lý do bắt buộc, tối đa 500 ký tự.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await iam.LockPolicyAsync(ct).ConfigureAwait(false);
            await permissions.RequireAsync(IamPermissions.Approve, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay) return await ReplayAsync(replay, ct).ConfigureAwait(false);
            await stepUp.RequireStepUpAsync(currentSessionId, "iam.auth_policy.approve", ct).ConfigureAwait(false);

            var change = await RequiredChangeAsync(command.Id, ct).ConfigureAwait(false);
            var current = await store.GetPolicyAsync(ct).ConfigureAwait(false);
            if (current.Version != command.Version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (change.Status != "pending_approval" || !change.RequiresApproval || change.Revision != current.LastRevision || change.BasePolicyVersion != current.PolicyVersion)
                throw Conflict();
            IamIntegrity.Verify(change.Checksum, command.Checksum);
            if (change.ProposedBy == Actor)
                throw new ErpException(new ErpError("iam.approval.independent_required", ErrorKind.Forbidden, "Người duyệt phải độc lập với người đề xuất (SOD-12)."));

            await store.ApplyChangeAsync(current, change, ct).ConfigureAwait(false);
            var updated = await store.GetPolicyAsync(ct).ConfigureAwait(false);
            var applied = await RequiredChangeAsync(command.Id, ct).ConfigureAwait(false);
            await RecordAsync("auth_policy.changed", applied.Id, updated.Version, Snapshot(updated, applied), command.Reason, ct, Snapshot(current, null)).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "iam.auth_policy_revision", applied.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return new AuthPolicyResult(updated, applied);
        }, cancellationToken);
    }

    private Guid Tenant => scopes.Current.RequiredTenant.Value;
    private Guid Actor => scopes.Current.RequiredUser.Value;
    private void RequireTenantScope()
    {
        if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null)
            throw new ErpException(PlatformErrors.Forbidden("iam.tenant_scope"));
        _ = Actor; _ = Tenant;
    }
    private async Task<AuthPolicyResult> ReplayAsync(IdempotencyResult replay, CancellationToken ct)
    {
        if (replay.ErrorCode is not null)
            throw new ErpException(new ErpError(replay.ErrorCode, Enum.TryParse<ErrorKind>(replay.ErrorKind, out var kind) ? kind : ErrorKind.BusinessRule, replay.ErrorMessage ?? "Request trước bị từ chối."));
        if (replay.ResourceType != "iam.auth_policy_revision" || replay.ResourceId is not { } id) throw Conflict();
        return new AuthPolicyResult(await store.GetPolicyAsync(ct).ConfigureAwait(false), await RequiredChangeAsync(id, ct).ConfigureAwait(false));
    }
    private async Task<AuthPolicyChange> RequiredChangeAsync(Guid id, CancellationToken ct)
    {
        var change = await store.GetChangeAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("auth policy change"));
        IamIntegrity.Verify(change.Checksum, AuthPolicyIntegrity.ChangeHash(Tenant, change));
        return change;
    }
    private async Task RecordAsync(string action, Guid id, long version, object after, string reason, CancellationToken ct, object before)
    {
        await audit.WriteAsync(new AuditEntry("iam." + action, "iam.auth_policy", id, "IAM-01", reason.Trim(),
            Before: JsonSerializer.SerializeToElement(before), After: JsonSerializer.SerializeToElement(after)), ct).ConfigureAwait(false);
        await outbox.AppendAsync(new IntegrationEvent("iam.auth_policy_changed", 1, null, "iam.auth_policy", id, version,
            JsonSerializer.SerializeToElement(new { changeId = id, version, action })), ct).ConfigureAwait(false);
    }
    private static object Snapshot(AuthPolicy p, AuthPolicyChange? c) => new
    {
        p.RequireMfaAdminFinance,
        p.RequireMfaAllUsers,
        p.StepUpMaxAgeMinutes,
        p.SessionIdleMinutes,
        p.SessionAbsoluteHours,
        p.PolicyVersion,
        p.Version,
        changeId = c?.Id,
        status = c?.Status,
    };
    private static ErpException Invalid(string field, string message) => new(PlatformErrors.InvalidField(field, "iam.input.invalid", message));
    private static ErpException Conflict() => new(new ErpError("iam.auth_policy.conflict", ErrorKind.Conflict, "Chính sách xác thực đã thay đổi; tải lại."));
}
