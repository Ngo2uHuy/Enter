namespace Erp.Core.Platform.Identity;

public sealed record IamRole(Guid Id, string Code, string Name, long Version, long PolicyVersion, long LastRevision,
    string State, IReadOnlyList<string> Permissions);
public sealed record IamRoleChange(Guid Id, Guid RoleId, long Revision, long BasePolicyVersion, string Name,
    IReadOnlyList<string> Permissions, bool RequiresApproval, string Status, Guid ProposedBy, string Checksum, string Reason);
public sealed record IamMember(Guid Id, Guid UserId, string DisplayName, string State, DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveTo,
    long Version = 1, string UserState = "active");
public sealed record IamGrantDisplay(string MemberName, string RoleCode, string RoleName, string? CompanyCode, string? CompanyName,
    long CurrentRolePolicyVersion, Guid? RevokedBy, DateTimeOffset? RevokedAt, string? RevokedReason);
public sealed record IamGrant(Guid Id, Guid MembershipId, Guid UserId, Guid RoleId, long RolePolicyVersion,
    Guid? CompanyId, DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveTo, string State, long Version,
    bool RequiresApproval, Guid ProposedBy, Guid? ApprovedBy, string Checksum, string Reason, IamGrantDisplay? Display = null);
public sealed record IamConflict(string RuleId, Guid MembershipId);
public sealed record SaveIamRole(Guid? Id, long? Version, string Code, string Name, IReadOnlyList<string> Permissions, string Reason);
public sealed record ProposeIamGrant(Guid MembershipId, long MembershipVersion, Guid RoleId, long RolePolicyVersion, Guid? CompanyId, DateTimeOffset? EffectiveFrom, DateTimeOffset? EffectiveTo, string Reason);
public sealed record ReviewIamChange(Guid Id, long Version, string Checksum, string Reason);
public sealed record IamRoleResult(IamRole Role, IamRoleChange Change);

public interface IIamAdministrationStore
{
    Task LockPolicyAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<IamRole>> ListRolesAsync(string? afterCode, int limit, CancellationToken cancellationToken);
    Task<IamRole?> GetRoleAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<IamRoleChange>> ListRoleChangesAsync(Guid roleId, long? before, int limit, CancellationToken cancellationToken);
    Task<IamRoleChange?> GetRoleChangeAsync(Guid id, CancellationToken cancellationToken);
    Task CreateRoleAsync(IamRole role, CancellationToken cancellationToken);
    Task InsertRoleChangeAsync(IamRoleChange change, CancellationToken cancellationToken);
    Task ApplyRoleChangeAsync(IamRoleChange change, CancellationToken cancellationToken);
    Task RetireRoleAsync(IamRole role, CancellationToken cancellationToken);
    Task<bool> UserHasRoleAsync(Guid userId, Guid roleId, CancellationToken cancellationToken);
    Task<IReadOnlyList<IamConflict>> FindConflictsAsync(Guid? replacedRoleId, IReadOnlyList<string> candidatePermissions,
        IamGrant? candidateGrant, IReadOnlyList<Authorization.SodRule> rules, CancellationToken cancellationToken);
    Task<IReadOnlyList<IamMember>> ListMembersAsync(Guid? after, int limit, CancellationToken cancellationToken);
    Task<IamMember?> GetMemberAsync(Guid id, CancellationToken cancellationToken);
    Task<int> RevokeMemberGrantsAsync(Guid membershipId, string reason, CancellationToken cancellationToken);
    Task SetMemberStateAsync(IamMember member, string state, string reason, CancellationToken cancellationToken);
    Task<bool> CompanyExistsAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<IamGrant>> ListGrantsAsync(Guid? after, int limit, CancellationToken cancellationToken);
    Task<IamGrant?> GetGrantAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> GrantOverlapsAsync(IamGrant grant, CancellationToken cancellationToken);
    Task InsertGrantAsync(IamGrant grant, CancellationToken cancellationToken);
    Task SetGrantStateAsync(IamGrant grant, string state, Guid? approvedBy, string reason, CancellationToken cancellationToken);
}
