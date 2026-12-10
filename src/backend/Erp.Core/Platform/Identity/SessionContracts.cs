using Erp.BuildingBlocks.Errors;

namespace Erp.Core.Platform.Identity;

public sealed record SessionLifetime(int IdleMinutes, int AbsoluteHours)
{
    public void Validate()
    {
        if (IdleMinutes is < 5 or > 240 || AbsoluteHours is < 1 or > 24 || IdleMinutes > AbsoluteHours * 60)
            throw new ArgumentOutOfRangeException(nameof(IdleMinutes), "BFF idle 5..240 phút, absolute 1..24 giờ, idle ≤ absolute.");
    }
}

/// <summary>Secret chỉ chuyển vào protected cookie; không serialize response/log/audit.</summary>
public sealed class IssuedSession(Guid id, string secret, DateTimeOffset absoluteExpiresAt)
{
    public Guid Id { get; } = id;
    public string Secret { get; } = secret;
    public DateTimeOffset AbsoluteExpiresAt { get; } = absoluteExpiresAt;
}

public sealed record SessionAuthState(Guid SessionId, bool MfaVerified, DateTimeOffset? MfaVerifiedAt, DateTimeOffset? AuthTime);

public sealed record BackchannelLogoutCommand(string Issuer, string Jti, string? Subject, string? IdpSessionId, DateTimeOffset ExpiresAt);

public sealed record BackchannelLogoutResult(bool Replayed, int RevokedSessions);

public interface ISessionRegistry
{
    Task<IssuedSession> RegisterAsync(AuthenticatedPrincipal principal, SessionLifetime lifetime, CancellationToken cancellationToken);
    Task<bool> ValidateAsync(AuthenticatedPrincipal principal, string secret, bool touch, CancellationToken cancellationToken);
    Task<bool> RecordStepUpAsync(AuthenticatedPrincipal principal, string secret, CancellationToken cancellationToken);
    Task RevokeCurrentAsync(AuthenticatedPrincipal principal, string secret, CancellationToken cancellationToken);
    Task<BackchannelLogoutResult> RevokeFromBackchannelAsync(BackchannelLogoutCommand command, CancellationToken cancellationToken);
    /// <summary>Trong membership transaction tenant đã xác minh; touch=false chỉ kiểm hints, không cấp/touch binding.</summary>
    Task<bool> UseTenantAsync(AuthenticatedPrincipal principal, Guid tenantId, Guid userId, bool touch, CancellationToken cancellationToken);
    Task<SessionAuthState?> GetAuthStateAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken);
}

public sealed record TenantSession(Guid Id, Guid UserId, Guid MembershipId, string DisplayName,
    DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt, DateTimeOffset IdleExpiresAt, DateTimeOffset AbsoluteExpiresAt,
    string State, long Version, bool Current, DateTimeOffset? RevokedAt, Guid? RevokedBy, string? RevokedReason);

public interface ITenantSessionStore
{
    Task<IReadOnlyList<TenantSession>> ListAsync(Guid? owner, Guid? after, int limit, Guid currentSessionId, CancellationToken cancellationToken);
    Task<TenantSession?> GetAsync(Guid id, Guid currentSessionId, CancellationToken cancellationToken);
    Task RevokeAsync(TenantSession session, string reason, CancellationToken cancellationToken);
}

public static class SessionErrors
{
    public static ErpException Required() => new(new ErpError("iam.session.required", ErrorKind.Unauthenticated, "Cần đăng nhập lại."));
}
