using Erp.BuildingBlocks.Scope;

namespace Erp.Core.Platform.Identity;

/// <summary>Danh tính đã xác minh từ IdP (issuer + subject). Không chứa tenant/company tự khai.</summary>
public sealed record AuthenticatedPrincipal(string Issuer, string Subject, string? DisplayName, Guid? SessionId = null,
    string? Email = null, bool EmailVerified = false, string? IdpSessionId = null, DateTimeOffset? AuthTime = null, bool MfaVerified = false);

public sealed record CompanySummary(Guid Id, string Code, string Name);

public sealed record TenantMembershipSummary(Guid TenantId, string TenantName, IReadOnlyList<CompanySummary> Companies);

public sealed record SessionSummary(Guid UserId, string DisplayName, IReadOnlyList<TenantMembershipSummary> Memberships);

/// <summary>
/// Membership resolution (ARCH §3.1): tenant/company từ route chỉ là input; scope chỉ được dựng khi user có membership
/// active và role assignment hiệu lực trên company. Không thỏa → null (API trả 404 theo disclosure policy).
/// </summary>
public interface IMembershipResolver
{
    Task<ExecutionScope?> ResolveCompanyScopeAsync(AuthenticatedPrincipal principal, Guid tenantId, Guid companyId, string correlationId, CancellationToken cancellationToken);

    Task<ExecutionScope?> ResolveTenantScopeAsync(AuthenticatedPrincipal principal, Guid tenantId, string correlationId, CancellationToken cancellationToken);

    /// <summary>Danh sách gợi ý cho UI chọn context; server vẫn kiểm membership mỗi request.</summary>
    Task<SessionSummary?> GetSessionAsync(AuthenticatedPrincipal principal, CancellationToken cancellationToken);
}
