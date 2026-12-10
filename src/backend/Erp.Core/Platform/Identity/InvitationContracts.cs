namespace Erp.Core.Platform.Identity;

public sealed record InvitationDisplay(string? InitialRoleCode, string? InitialRoleName, string? InitialCompanyCode,
    string? InitialCompanyName, string? TargetUserDisplayName, string? InvitedByDisplayName);

public sealed record IamInvitation(Guid Id, string RecipientEmail, string? RecipientDisplayName, Guid? TargetUserId,
    Guid? InitialRoleId, long? InitialRolePolicyVersion, Guid? InitialCompanyId, bool InitialRequiresApproval,
    DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveTo, DateTimeOffset ExpiresAt, string Status,
    Guid InvitedBy, DateTimeOffset CreatedAt, Guid? AcceptedBy, DateTimeOffset? AcceptedAt, Guid? MembershipId,
    Guid? RevokedBy, DateTimeOffset? RevokedAt, string? RevokedReason, long Version, string Checksum, string Reason,
    InvitationDisplay? Display = null);

public sealed record CreateInvitation(string RecipientEmail, string? RecipientDisplayName, Guid? TargetMembershipId,
    long? TargetMembershipVersion, Guid? InitialRoleId, long? InitialRolePolicyVersion, Guid? InitialCompanyId,
    DateTimeOffset? EffectiveFrom, DateTimeOffset? EffectiveTo, int? ExpiresInHours, string Reason);

/// <summary>Token plaintext chỉ trả một lần khi tạo mới; replay hoặc GET trả null.</summary>
public sealed record CreatedInvitation(IamInvitation Invitation, string? Token, string? AcceptPath);

public sealed record RevokeInvitation(Guid Id, long Version, string Checksum, string Reason);

public sealed record InvitationPreview(Guid InvitationId, Guid TenantId, string TenantName, string RecipientEmail,
    bool RecipientMatches, DateTimeOffset ExpiresAt, string Status, string? InitialRoleCode, string? InitialRoleName,
    string? InitialCompanyCode, string? InitialCompanyName, bool InitialRequiresApproval, bool Recovery);

public sealed record AcceptedInvitation(Guid TenantId, string TenantName, Guid MembershipId, string MembershipState,
    bool Recovered, Guid? InitialGrantId, string? InitialGrantState, string? InitialGrantNote);

public sealed record InvitationAcceptanceContext(Guid TenantId, Guid UserId, string UserState, string? VerifiedEmail,
    string TenantName, IamInvitation Invitation, IamMember? ExistingMember, IamRole? InitialRole, bool InitialCompanyActive);

public sealed record InvitationAcceptPlan(Guid MembershipId, bool IsRecovery, DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo, IamGrant? InitialGrant, string? InitialGrantNote, string Reason);

public interface IInvitationStore
{
    Task<IReadOnlyList<IamInvitation>> ListAsync(Guid? after, int limit, CancellationToken cancellationToken);
    Task<IamInvitation?> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> HasPendingForEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task<IamMember?> FindMemberByEmailOrUserAsync(string normalizedEmail, Guid? userId, CancellationToken cancellationToken);
    Task<string?> GetUserEmailAsync(Guid userId, CancellationToken cancellationToken);
    Task InsertAsync(IamInvitation invitation, string tokenHash, CancellationToken cancellationToken);
    Task RevokeAsync(IamInvitation invitation, string reason, CancellationToken cancellationToken);
}

public interface IInvitationAcceptanceStore
{
    Task<InvitationPreview?> PreviewAsync(AuthenticatedPrincipal principal, string tokenHash, string correlationId, CancellationToken cancellationToken);
    Task<AcceptedInvitation> AcceptAsync(AuthenticatedPrincipal principal, string tokenHash, string correlationId,
        Func<InvitationAcceptanceContext, CancellationToken, Task<InvitationAcceptPlan>> planAcceptance, CancellationToken cancellationToken);
}
