using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Erp.Core.Platform.Governance;

public sealed record DataScopeGrant(Guid Id, Guid MembershipId, string MemberName, string ScopeKind,
    Guid? OrgUnitId, string? OrgUnitCode, Guid? WarehouseId, string? WarehouseCode, string State,
    Guid GrantedBy, string Reason, long Version);

public sealed record CreateDataScopeCommand(Guid MembershipId, string ScopeKind, Guid? OrgUnitId, Guid? WarehouseId, string Reason);

public sealed record FieldMaskingRule(string FieldKey, string Classification, string MaskStrategy,
    string UnmaskPermissionKey, bool Mandatory, long Version, string Reason);

public sealed record SaveFieldMaskingCommand(string FieldKey, string MaskStrategy, long Version, string Reason);

public sealed record SodRuleDefinition(string RuleId, string DefaultEnforcement, bool HardBlockLocked,
    string Enforcement, bool Enabled, string ConflictPair, string Risk, string CompensatingControl, long Version);

public sealed record SaveSodRuleCommand(string RuleId, string Enforcement, bool Enabled, long Version, string Reason);

public sealed record SodExceptionRecord(Guid Id, string RuleId, Guid MembershipId, string MemberName, Guid MemberUserId,
    Guid? CompanyId, string? CompanyCode, string CompensatingControl, string Reason, DateTimeOffset EffectiveFrom,
    DateTimeOffset ExpiresAt, string Status, Guid RequestedBy, Guid? ApprovedBy, string Checksum, long Version);

public sealed record CreateSodExceptionCommand(string RuleId, Guid MembershipId, Guid? CompanyId,
    string CompensatingControl, string Reason, DateTimeOffset? EffectiveFrom, int DurationDays);

public interface IAbacScopeEvaluator
{
    Task<IReadOnlySet<Guid>?> GetAllowedWarehouseIdsAsync(CancellationToken cancellationToken);
    Task<IReadOnlySet<Guid>?> GetAllowedOrgUnitIdsAsync(CancellationToken cancellationToken);
    Task RequireWarehouseAccessAsync(Guid warehouseId, CancellationToken cancellationToken);
    Task RequireOrgUnitAccessAsync(Guid orgUnitId, CancellationToken cancellationToken);
}

public interface IFieldMaskingService
{
    string? Mask(string? value, string strategy);
    Task<string?> ApplyAsync(string fieldKey, string? value, CancellationToken cancellationToken);
}

public interface IGovernanceStore
{
    Task<IReadOnlyList<DataScopeGrant>> ListDataScopesAsync(Guid? membershipId, int limit, CancellationToken cancellationToken);
    Task<DataScopeGrant?> GetDataScopeAsync(Guid id, CancellationToken cancellationToken);
    Task InsertDataScopeAsync(DataScopeGrant grant, CancellationToken cancellationToken);
    Task RevokeDataScopeAsync(DataScopeGrant grant, string reason, CancellationToken cancellationToken);
    Task<IReadOnlyList<FieldMaskingRule>> ListFieldPoliciesAsync(CancellationToken cancellationToken);
    Task UpsertFieldPolicyAsync(FieldMaskingRule rule, CancellationToken cancellationToken);
    Task<IReadOnlyList<(string RuleId, string Enforcement, bool Enabled, long Version)>> ListSodOverridesAsync(CancellationToken cancellationToken);
    Task UpsertSodOverrideAsync(string ruleId, string enforcement, bool enabled, long expectedVersion, string reason, CancellationToken cancellationToken);
    Task<IReadOnlyList<SodExceptionRecord>> ListSodExceptionsAsync(Guid? afterId, int limit, CancellationToken cancellationToken);
    Task<SodExceptionRecord?> GetSodExceptionAsync(Guid id, CancellationToken cancellationToken);
    Task InsertSodExceptionAsync(SodExceptionRecord record, CancellationToken cancellationToken);
    Task SetSodExceptionStateAsync(SodExceptionRecord record, string state, Guid? approvedBy, string reason, CancellationToken cancellationToken);
}

public static class GovernanceIntegrity
{
    public static string ExceptionHash(Guid tenant, SodExceptionRecord r) => Convert.ToHexStringLower(SHA256.HashData(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new object?[]
        {
            tenant, r.Id, r.RuleId, r.MembershipId, r.CompanyId, r.CompensatingControl,
            r.Reason, r.EffectiveFrom.ToUniversalTime(), r.ExpiresAt.ToUniversalTime(), r.RequestedBy,
        }))));
}
