using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Workflow.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Workflow.Application;

[Capability("WFL-01")]
[Capability("WFL-02")]
[Capability("WFL-04")]
public sealed class ApprovalWorkflowService(ITransactionRunner transactions, IWorkflowStore store, IPermissionService permissions,
    IStepUpVerifier stepUp, IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<ApprovalInstanceDto>> ListAsync(string? state, string? docType, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "1..100.");
        return transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(WorkflowPermissions.RequestView, c).ConfigureAwait(false); return await store.ListInstancesAsync(state, docType, limit, c).ConfigureAwait(false); }, ct);
    }

    public Task<ApprovalInstanceDto> GetAsync(Guid id, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(WorkflowPermissions.RequestView, c).ConfigureAwait(false); return await store.GetInstanceAsync(id, c).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("approval request")); }, ct);

    public Task<ApprovalInstanceDto> SubmitAsync(SubmitApprovalRequestCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var docType = string.IsNullOrWhiteSpace(cmd.DocumentType) ? throw Invalid("documentType", "Required.") : cmd.DocumentType.Trim();
        if (cmd.DocumentId == Guid.Empty || cmd.DocumentVersion < 1 || string.IsNullOrWhiteSpace(cmd.DocumentChecksum)) throw Invalid("document", "Invalid.");
        if (!DecimalText.TryParse(cmd.GrossAmount, 8, 20, out var gross)) throw Invalid("grossAmount", "Invalid.");
        if (!DecimalText.TryParse(cmd.ApprovalRate, 12, 20, out var rate) || rate <= 0m) throw Invalid("approvalRate", "Rate > 0.");
        var cur = (cmd.CurrencyCode?.Trim() ?? "").ToUpperInvariant();
        if (cur.Length is < 3 or > 10) throw Invalid("currencyCode", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(WorkflowPermissions.RequestSubmit, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var policy = await store.GetActivePolicyAsync(docType, ct).ConfigureAwait(false);
            var n1 = policy is not null && DecimalText.TryParse(policy.N1Amount, 8, 20, out var p1) ? p1 : WorkflowMath.DefaultN1Vnd;
            var n2 = policy is not null && DecimalText.TryParse(policy.N2Amount, 8, 20, out var p2) ? p2 : WorkflowMath.DefaultN2Vnd;
            var (vnd, levels) = WorkflowMath.EvaluateThresholds(gross, rate, 0m, n1, n2);
            var id = ids.NewId();
            var now = clock.UtcNow;
            string[] roles = [policy?.Level1RoleCode ?? "KTT", policy?.Level2RoleCode ?? "GD", policy?.Level3RoleCode ?? "ApproverL3"];
            var steps = Enumerable.Range(1, levels).Select(l => new ApprovalStepDto(ids.NewId(), id, l, roles[l - 1], "pending", null, null, null, null, null)).ToList();
            var dto = new ApprovalInstanceDto(id, docType, cmd.DocumentId, cmd.DocumentVersion, cmd.DocumentChecksum.Trim(), DecimalText.Format(gross), cur, DecimalText.Format(rate), DecimalText.Format(vnd), policy?.Id, levels, 1, "pending", actor, now, null, cmd.Reason?.Trim(), 1, steps);
            await store.InsertInstanceAsync(dto, gross, rate, vnd, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("wfl.request.submitted", "wfl.request", dto.Id, "WFL-01", cmd.Reason?.Trim() ?? "Submit", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "wfl.request", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<ApprovalInstanceDto> DecideAsync(DecideApprovalRequestCommand cmd, bool approve, Guid sessionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (!approve && (string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Trim().Length > 500)) throw Invalid("reason", "Rejection reason required.");
        var reason = cmd.Reason?.Trim();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(approve ? WorkflowPermissions.RequestApprove : WorkflowPermissions.RequestReject, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetInstanceAsync(cmd.InstanceId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("approval request"));
            if (cur.Version != cmd.Version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State != "pending") throw new ErpException(new ErpError("wfl.request.not_pending", ErrorKind.Conflict, "Not pending."));
            if (cur.DocumentVersion != cmd.ExpectedDocumentVersion || !string.Equals(cur.DocumentChecksum, cmd.ExpectedDocumentChecksum, StringComparison.Ordinal))
                throw new ErpException(new ErpError("wfl.request.version_changed", ErrorKind.Conflict, "Document changed; re-submit required."));
            if (cur.SubmittedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Maker cannot self-approve (SOD-03)."));
            if (cur.Steps.Any(s => s.State == "approved" && s.ActorUserId == actor))
                throw new ErpException(new ErpError("iam.sod.duplicate_approver", ErrorKind.Forbidden, "Duplicate approver across levels."));
            var now = clock.UtcNow;
            var delegatorId = await ValidateDelegationAsync(cur, actor, cmd.DelegationId, now, ct).ConfigureAwait(false);
            if (approve && cur.RequiredLevels > 1) await stepUp.RequireStepUpAsync(sessionId, "wfl.request.approve", ct).ConfigureAwait(false);
            var step = cur.Steps.FirstOrDefault(s => s.LevelNo == cur.CurrentLevel && s.State == "pending") ?? throw new ErpException(new ErpError("wfl.step.not_found", ErrorKind.Conflict, "Step missing."));
            var nextStep = step with { State = approve ? "approved" : "rejected", ActorUserId = actor, DelegatorUserId = delegatorId, DelegationId = cmd.DelegationId, DecisionReason = reason, DecidedAt = now };
            var nextState = !approve ? "rejected" : (cur.CurrentLevel >= cur.RequiredLevels ? "approved" : "pending");
            var nextLevel = !approve ? cur.CurrentLevel : cur.CurrentLevel + 1;
            DateTimeOffset? doneAt = nextState is "approved" or "rejected" ? now : null;
            await store.RecordDecisionAsync(cur, nextStep, nextState, nextLevel, doneAt, ct).ConfigureAwait(false);
            var saved = await store.GetInstanceAsync(cur.Id, ct).ConfigureAwait(false) ?? cur with { State = nextState, CurrentLevel = nextLevel, CompletedAt = doneAt, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry(approve ? "wfl.request.approved" : "wfl.request.rejected", "wfl.request", saved.Id, "WFL-01", reason ?? "Approved", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "wfl.request", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    public Task InvalidateOnDocumentChangeAsync(string documentType, Guid documentId, string reason, CancellationToken ct)
        => transactions.ExecuteAsync(async c => { RequireCompany(); await store.InvalidatePendingForDocumentAsync(documentType, documentId, reason, c).ConfigureAwait(false); await audit.WriteAsync(new AuditEntry("wfl.request.invalidated", "wfl.request", documentId, "WFL-02", reason), c).ConfigureAwait(false); return true; }, ct);

    private async Task<Guid?> ValidateDelegationAsync(ApprovalInstanceDto cur, Guid actor, Guid? delegationId, DateTimeOffset now, CancellationToken ct)
    {
        if (delegationId is not { } id) return null;
        var del = await store.GetDelegationAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("approval delegation"));
        if (del.Status != "active" || now < del.StartsAt || now >= del.EndsAt) throw new ErpException(new ErpError("wfl.delegation.expired_or_revoked", ErrorKind.Forbidden, "Expired or revoked."));
        if (del.DelegateUserId != actor) throw new ErpException(new ErpError("wfl.delegation.wrong_actor", ErrorKind.Forbidden, "Wrong delegate."));
        if (!del.DocumentTypes.Contains(cur.DocumentType, StringComparer.Ordinal)) throw new ErpException(new ErpError("wfl.delegation.scope_mismatch", ErrorKind.Forbidden, "Out of scope."));
        if (!DecimalText.TryParse(del.MaxAmount, 8, 20, out var maxAmt) || !DecimalText.TryParse(cur.GrossAmountVnd, 8, 20, out var amtVnd) || amtVnd > maxAmt)
            throw new ErpException(new ErpError("wfl.delegation.amount_exceeded", ErrorKind.Forbidden, "Exceeds max amount."));
        if (del.DelegatorUserId == cur.SubmittedBy) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "SoD via delegator (WFL-04)."));
        return del.DelegatorUserId;
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("wfl.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "wfl.input.invalid", m));
}
