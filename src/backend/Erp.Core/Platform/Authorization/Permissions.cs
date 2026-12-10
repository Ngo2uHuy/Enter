using Erp.BuildingBlocks.Errors;

namespace Erp.Core.Platform.Authorization;

/// <summary>Permission key <c>module.resource.action</c> (PERMISSION-MATRIX §1). Key là hợp đồng ổn định.</summary>
public readonly record struct PermissionKey
{
    public PermissionKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Split('.').Length < 3 || value.Any(char.IsUpper))
        {
            throw new ArgumentException("Permission key phải dạng module.resource.action chữ thường.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;
}

/// <summary>Định nghĩa permission trong registry: key, capability nguồn, độ nhạy (step-up/không cache).</summary>
public sealed record PermissionDefinition(PermissionKey Key, string CapabilityId, string Description, bool Sensitive);

/// <summary>Module đăng ký permission của mình vào registry (deny-by-default: key không đăng ký không được grant).</summary>
public interface IPermissionModule
{
    IEnumerable<PermissionDefinition> Permissions { get; }

    IEnumerable<SodRule> SodRules { get; }
}

/// <summary>
/// Policy service nội bộ (ADR-015): grant theo role assignment có scope tenant/company, deny-by-default.
/// Đánh giá trong transaction hiện hành (transaction-time), không dùng cache cho quyết định nhạy cảm.
/// </summary>
public interface IPermissionService
{
    Task<bool> HasAsync(PermissionKey permission, CancellationToken cancellationToken);

    /// <summary>Ném 403 (resource trong scope nhưng thiếu quyền action).</summary>
    Task RequireAsync(PermissionKey permission, CancellationToken cancellationToken);

    /// <summary>Tập permission hiệu lực của user ở scope hiện tại (cho UI; server vẫn kiểm mỗi request).</summary>
    Task<IReadOnlyCollection<string>> GetEffectiveAsync(CancellationToken cancellationToken);
}

public sealed class PermissionCatalog
{
    private readonly Dictionary<string, PermissionDefinition> _definitions;

    public PermissionCatalog(IEnumerable<IPermissionModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        var list = modules.ToList();
        _definitions = new Dictionary<string, PermissionDefinition>(StringComparer.Ordinal);
        foreach (var definition in list.SelectMany(m => m.Permissions))
        {
            if (!_definitions.TryAdd(definition.Key.Value, definition))
            {
                throw new InvalidOperationException($"Permission {definition.Key} đăng ký trùng.");
            }
        }

        SodRules = list.SelectMany(m => m.SodRules).ToList();
    }

    public IReadOnlyCollection<PermissionDefinition> All => _definitions.Values;

    public IReadOnlyList<SodRule> SodRules { get; }

    public bool IsRegistered(PermissionKey key) => _definitions.ContainsKey(key.Value);

    public PermissionDefinition Get(PermissionKey key)
        => _definitions.TryGetValue(key.Value, out var d) ? d : throw new ErpException(PlatformErrors.Forbidden(key.Value));
}
