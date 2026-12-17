using System.Text.Json;
using System.Text.Json.Serialization;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Traceability;

namespace Erp.Core.Platform.Configuration;

public abstract class ConfigDefinition(string key, int schemaVersion, string description, string owner, bool sensitive, IReadOnlySet<ConfigScopeType> allowedScopes)
{
    public string Key { get; } = key;
    public string Description { get; } = description;
    public string Owner { get; } = owner;
    public string MergePolicy => "replace";
    public string OverridePolicy => Sensitive ? "guarded-company-only" : "allowed-scope-replace";
    public string EffectivePolicy => Sensitive ? "independent-approval-before-publish" : "explicit-publish";
    public string MigrationPolicy => "new-revision-no-retroactive-posted";
    public int SchemaVersion { get; } = schemaVersion;
    public bool Sensitive { get; } = sensitive;
    public IReadOnlySet<ConfigScopeType> AllowedScopes { get; } = allowedScopes;
    public abstract JsonElement DefaultValue { get; }
    public string ValueType => DefaultValue.ValueKind switch
    {
        JsonValueKind.String => "string",
        JsonValueKind.True or JsonValueKind.False => "boolean",
        JsonValueKind.Array => "array",
        JsonValueKind.Object => "object",
        _ => throw new InvalidOperationException("Registry chỉ chứa kiểu JSON được khai báo rõ."),
    };
    public abstract JsonElement Validate(JsonElement value);
}

public sealed class ConfigDefinition<T>(ConfigKey<T> key, string description, string owner) : ConfigDefinition(key.Key, key.SchemaVersion, description, owner, key.Sensitive, key.AllowedScopes)
{
    public ConfigKey<T> TypedKey { get; } = key;
    public override JsonElement DefaultValue => JsonSerializer.SerializeToElement(TypedKey.DefaultValue, ConfigJson.Options);

    public override JsonElement Validate(JsonElement value)
    {
        try
        {
            if (value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null || value.GetRawText().Length > 16384)
            {
                throw new JsonException();
            }

            RejectDuplicateProperties(value);
            var parsed = value.Deserialize<T>(StrictJson);
            if (parsed is not null) parsed = TypedKey.Normalize(parsed);
            if (parsed is null || !TypedKey.Validator(parsed))
            {
                throw new JsonException();
            }

            return JsonSerializer.SerializeToElement(parsed, ConfigJson.Options);
        }
        catch (JsonException)
        {
            throw new ErpException(PlatformErrors.InvalidField("value", "configuration.value_invalid", "Giá trị không đúng schema/guardrail đã đăng ký."));
        }
    }

    private static readonly JsonSerializerOptions StrictJson = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        PropertyNameCaseInsensitive = false,
        MaxDepth = 8,
    };

    private static void RejectDuplicateProperties(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in value.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    throw new JsonException();
                }

                RejectDuplicateProperties(property.Value);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                RejectDuplicateProperties(item);
            }
        }
    }
}

public sealed record ApprovalThresholds(string N0, string N1, string N2);

[Capability("CFG-01")]
[Capability("CFG-03")]
public sealed class ConfigCatalog
{
    public static readonly ConfigKey<string> Density = new("ui.density", 1, "comfortable", Scopes, false)
    {
        Validator = value => value is "comfortable" or "compact",
    };
    public static readonly ConfigKey<string> Locale = new("ui.locale", 1, "vi", Scopes, false)
    {
        Normalize = UiLocales.Normalize,
        Validator = UiLocales.IsSupported,
    };
    public static readonly ConfigKey<ApprovalThresholds> Thresholds = new("workflow.approval.thresholds", 1,
        new ApprovalThresholds("0", "50000000", "500000000"), new HashSet<ConfigScopeType> { ConfigScopeType.Company }, true)
    {
        Validator = value => DecimalText.TryParse(value.N0, 0, 20, out var n0) && n0 == 0m
            && DecimalText.TryParse(value.N1, 6, 20, out var n1) && n1 > 0m
            && DecimalText.TryParse(value.N2, 6, 20, out var n2) && n2 >= n1,
    };

    private static IReadOnlySet<ConfigScopeType> Scopes => new HashSet<ConfigScopeType> { ConfigScopeType.Tenant, ConfigScopeType.Company };

    public IReadOnlyList<ConfigDefinition> All { get; }

    public ConfigCatalog(IEnumerable<IConfigModule>? modules = null)
    {
        ConfigDefinition[] builtins =
        [
            new ConfigDefinition<string>(Density, "Mật độ hiển thị mặc định", "experience"),
            new ConfigDefinition<string>(Locale, "Ngôn ngữ mặc định", "experience"),
            new ConfigDefinition<ApprovalThresholds>(Thresholds, "Ngưỡng duyệt theo functional currency của công ty; N0 luôn bằng 0", "finance"),
        ];
        All = builtins.Concat(modules?.SelectMany(module => module.Definitions) ?? []).ToList();
        if (All.GroupBy(definition => definition.Key, StringComparer.Ordinal).Any(group => group.Count() > 1))
            throw new InvalidOperationException("Config key đăng ký trùng giữa các module.");
    }

    public ConfigDefinition Get(string key) => All.FirstOrDefault(item => item.Key == key)
        ?? throw new ErpException(PlatformErrors.InvalidField("key", "configuration.key_unknown", "Khóa cấu hình chưa đăng ký."));

    public void Require<T>(ConfigKey<T> key)
    {
        if (Get(key.Key) is not ConfigDefinition<T> definition || !ReferenceEquals(definition.TypedKey, key))
        {
            throw new ErpException(PlatformErrors.InvalidField("key", "configuration.key_unknown", "Chỉ dùng key typed từ registry đã đăng ký."));
        }
    }
}
