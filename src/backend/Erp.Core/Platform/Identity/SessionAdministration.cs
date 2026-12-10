using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Identity;

[Capability("IAM-01")]
public sealed class SessionAdministration(ITransactionRunner transactions, ITenantSessionStore store,
    IIamAdministrationStore iam, IPermissionService permissions, IExecutionScopeAccessor scopes,
    IAuditWriter audit, IOutboxWriter outbox, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<TenantSession>> ListAsync(bool mine, Guid? after, int limit, Guid currentSessionId, CancellationToken cancellationToken)
    {
        if (limit is < 1 or > 100) throw new ErpException(PlatformErrors.InvalidField("limit", "iam.input.invalid", "limit từ 1..100."));
        return transactions.ReadAsync(async ct =>
        {
            RequireScope(currentSessionId);
            if (!mine) await permissions.RequireAsync(IamPermissions.SessionView, ct).ConfigureAwait(false);
            return await store.ListAsync(mine ? scopes.Current.RequiredUser.Value : null, after, limit, currentSessionId, ct).ConfigureAwait(false);
        }, cancellationToken);
    }

    public Task<TenantSession> RevokeAsync(Guid id, long version, string reason, Guid currentSessionId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new ErpException(PlatformErrors.InvalidField("reason", "iam.input.invalid", "Bắt buộc, tối đa 500 ký tự."));
        return transactions.ExecuteAsync(async ct =>
        {
            RequireScope(currentSessionId);
            await iam.LockPolicyAsync(ct).ConfigureAwait(false);
            var session = await store.GetAsync(id, currentSessionId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("session"));
            if (session.UserId != scopes.Current.RequiredUser.Value)
            {
                await permissions.RequireAsync(IamPermissions.SessionView, ct).ConfigureAwait(false);
                await permissions.RequireAsync(IamPermissions.SessionRevoke, ct).ConfigureAwait(false);
            }
            if (idempotency.Replay is { } replay)
            {
                if (replay.ErrorCode is not null) throw new ErpException(new ErpError(replay.ErrorCode, Enum.TryParse<ErrorKind>(replay.ErrorKind, out var kind) ? kind : ErrorKind.BusinessRule, replay.ErrorMessage ?? "Yêu cầu trước bị từ chối."));
                if (replay.ResourceType != "iam.session" || replay.ResourceId != id) throw Conflict();
                return session;
            }
            if (session.Current) throw new ErpException(new ErpError("iam.session.current_requires_logout", ErrorKind.Conflict, "Dùng Đăng xuất để kết thúc phiên hiện tại trên mọi tenant; không thu hồi binding hiện tại."));
            if (session.Version != version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (session.State != "active") throw Conflict();
            await store.RevokeAsync(session, reason.Trim(), ct).ConfigureAwait(false);
            var current = await store.GetAsync(id, currentSessionId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("session"));
            await audit.WriteAsync(new AuditEntry("iam.session.revoked", "iam.session", id, "IAM-01", reason.Trim(),
                Before: JsonSerializer.SerializeToElement(new { session.State, session.Version }),
                After: JsonSerializer.SerializeToElement(new { current.State, current.Version, current.UserId, current.MembershipId })), ct).ConfigureAwait(false);
            await outbox.AppendAsync(new IntegrationEvent("iam.session_revoked", 1, null, "iam.session", id, current.Version,
                JsonSerializer.SerializeToElement(new { sessionId = id, current.UserId, current.Version })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "iam.session", id, current.Version, null, null, null, null), ct).ConfigureAwait(false);
            return current;
        }, cancellationToken);
    }

    private void RequireScope(Guid sessionId)
    {
        if (sessionId == Guid.Empty) throw SessionErrors.Required();
        if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null)
            throw new ErpException(PlatformErrors.Forbidden("iam.tenant_scope"));
        _ = scopes.Current.RequiredUser;
        _ = scopes.Current.RequiredTenant;
    }
    private static ErpException Conflict() => new(new ErpError("iam.session.conflict", ErrorKind.Conflict, "Session đã thay đổi; tải lại."));
}
