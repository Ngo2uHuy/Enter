using System.Text.Json;

namespace Erp.Core.Platform.Configuration;

public enum ConfigScopeType
{
    Tenant,
    Company,
}

/// <summary>
/// Key cấu hình typed trong registry (CFG-01): kiểu giá trị, default, scope được phép, schema version.
/// Không có giá trị nào là SQL/JS thực thi (ADR-011).
/// </summary>
public sealed record ConfigKey<T>(string Key, int SchemaVersion, T DefaultValue, IReadOnlySet<ConfigScopeType> AllowedScopes, bool Sensitive)
{
    public Func<T, bool> Validator { get; init; } = static _ => true;
    public Func<T, T> Normalize { get; init; } = static value => value;
}

public sealed record ConfigRevisionInfo(string Key, ConfigScopeType ScopeType, Guid ScopeRef, long Revision, string Status, string Checksum);

public sealed record ConfigChange(Guid Id, string Key, ConfigScopeType ScopeType, Guid ScopeRef, long Revision,
    long Version, string Status, string Checksum, JsonElement Value, int SchemaVersion, bool RequiresApproval,
    DateTimeOffset EffectiveFrom, Guid CreatedBy, Guid? ApprovedBy, string Reason);

public sealed record ConfigTarget(ConfigScopeType ScopeType, Guid ScopeRef);

public sealed record ConfigHead(Guid Id, long LastRevision);

public sealed record ConfigResolved(string Key, JsonElement Value, string Source, long Revision, string? Checksum);

public sealed record ConfigEntry(string Key, string Description, bool Sensitive, ConfigResolved Resolved, long LatestRevision);

public sealed record ConfigRegistryEntry(string Key, string Description, int SchemaVersion, string ValueType, JsonElement DefaultValue,
    IReadOnlyList<string> AllowedScopes, bool Sensitive, string Owner, string MergePolicy, string OverridePolicy, string EffectivePolicy, string MigrationPolicy);

public sealed record ProposeConfig(string Key, JsonElement Value, long BaseRevision, DateTimeOffset? EffectiveFrom, string Reason);

public sealed record ConfigTransition(string Key, Guid Id, long Version, string Checksum, string Reason);

public interface IConfigChangeStore
{
    Task<ConfigHead> LockHeadAsync(string key, ConfigTarget target, CancellationToken cancellationToken);
    Task<long> GetLatestRevisionAsync(string key, ConfigTarget target, CancellationToken cancellationToken);
    Task<ConfigChange?> GetAsync(string key, Guid id, ConfigTarget target, bool forUpdate, CancellationToken cancellationToken);
    Task<IReadOnlyList<ConfigChange>> ListAsync(string key, ConfigTarget target, long? beforeRevision, int limit, CancellationToken cancellationToken);
    Task<ConfigResolved> ResolveAsync(ConfigDefinition definition, CancellationToken cancellationToken);
    Task InsertAsync(ConfigChange change, ConfigHead head, CancellationToken cancellationToken);
    Task SetStatusAsync(ConfigChange change, string status, Guid? approvedBy, CancellationToken cancellationToken);
    Task ActivateAsync(ConfigChange change, CancellationToken cancellationToken);
}

/// <summary>
/// Đọc typed trong transaction nghiệp vụ; mutation chỉ qua ConfigChangeHandler để giữ quyền/approval/audit/idempotency.
/// </summary>
public interface IConfigRegistry
{
    Task<T> GetEffectiveAsync<T>(ConfigKey<T> key, CancellationToken cancellationToken);

}

/// <summary>Module đăng ký key của mình qua public contract, platform không tham chiếu Application của module.</summary>
public interface IConfigModule
{
    IEnumerable<ConfigDefinition> Definitions { get; }
}

public static class ConfigJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
