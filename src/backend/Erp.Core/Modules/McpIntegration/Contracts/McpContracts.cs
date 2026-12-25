using System.Globalization;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Paging;

namespace Erp.Core.Modules.McpIntegration.Contracts;

public static class McpScopes
{
    public const string ReadWorkspace = "mcp.read.workspace";
    public const string ReadMasterData = "mcp.read.masterdata";
    public const string ReadWorkflow = "mcp.read.workflow";
    public const string ReadDocuments = "mcp.read.documents";
    public const string ReadSales = "mcp.read.sales";
    public const string ReadCrm = "mcp.read.crm";
    public const string ReadPurchasing = "mcp.read.purchasing";
    public const string ReadInventory = "mcp.read.inventory";
    public const string ReadManufacturing = "mcp.read.mfg";
    public const string ReadQms = "mcp.read.qms";
    public const string ReadFinance = "mcp.read.finance";
    public const string ReadReceivables = "mcp.read.receivables";
    public const string ReadPayables = "mcp.read.payables";
    public const string ReadTreasury = "mcp.read.treasury";
    public const string ReadAssets = "mcp.read.assets";
    public const string ReadHrm = "mcp.read.hrm";
    public const string WriteHrm = "mcp.write.hrm";
    public const string ReadPayroll = "mcp.read.payroll";
    public const string ReadTax = "mcp.read.tax";
    public const string ReadProjects = "mcp.read.projects";
    public const string ReadAnalytics = "mcp.read.analytics";
    public const string ReadEnterprise = "mcp.read.enterprise";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        ReadWorkspace,
        ReadMasterData,
        ReadWorkflow,
        ReadDocuments,
        ReadSales,
        ReadCrm,
        ReadPurchasing,
        ReadInventory,
        ReadManufacturing,
        ReadQms,
        ReadFinance,
        ReadReceivables,
        ReadPayables,
        ReadTreasury,
        ReadAssets,
        ReadHrm,
        WriteHrm,
        ReadPayroll,
        ReadTax,
        ReadProjects,
        ReadAnalytics,
        ReadEnterprise,
    };
}

public sealed record McpClientTokenDto(
    Guid Id,
    string Name,
    string TokenPrefix,
    IReadOnlyList<string> AllowedScopes,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? RevokedAt,
    DateTimeOffset? LastUsedAt,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    long Version);

public sealed record CreatedMcpTokenDto(
    McpClientTokenDto Token,
    string PlaintextToken);

public sealed record ResolvedMcpToken(
    Guid TokenId,
    Guid TenantId,
    Guid CompanyId,
    Guid CreatedBy,
    string Name,
    string TokenPrefix,
    IReadOnlyList<string> AllowedScopes);

public sealed record McpAuditLogDto(
    Guid Id,
    Guid TokenId,
    string TokenPrefix,
    string RpcMethod,
    string? ToolName,
    string Status,
    string? ErrorCode,
    int DurationMs,
    string CorrelationId,
    DateTimeOffset CreatedAt);

public sealed record McpCompanyOverviewDto(
    Guid TenantId,
    Guid CompanyId,
    string CompanyCode,
    string CompanyName,
    string FunctionalCurrency,
    IReadOnlyList<McpBranchItemDto> Branches);

public sealed record McpBranchItemDto(
    Guid Id,
    string Code,
    string Name,
    string State);

public sealed record McpToolProperty(
    string Name,
    string Type,
    string Description,
    bool Required);

public sealed record McpToolDescriptor(
    string Name,
    string RequiredScope,
    string Description,
    bool ReadOnly,
    bool Idempotent,
    IReadOnlyList<McpToolProperty> Properties,
    bool TenantScoped = false);

public interface IMcpToolProvider
{
    IReadOnlyList<McpToolDescriptor> Tools { get; }
    Task<object?> InvokeAsync(string toolName, JsonElement arguments, CancellationToken ct);
}

public static class McpToolArgs
{
    public static int Limit(JsonElement args, int defaultLimit = 50, int maxLimit = 200)
    {
        if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("limit", out var el))
        {
            if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var n))
                return Math.Clamp(n, 1, maxLimit);
            if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s))
                return Math.Clamp(s, 1, maxLimit);
        }
        return defaultLimit;
    }

    public static string? OptStr(JsonElement args, string prop)
        => args.ValueKind == JsonValueKind.Object && args.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String
            ? (string.IsNullOrWhiteSpace(el.GetString()) ? null : el.GetString()!.Trim())
            : null;

    public static string ReqStr(JsonElement args, string prop)
        => OptStr(args, prop) ?? throw new ErpException(PlatformErrors.InvalidField(prop, "mcp.invalid_argument", $"Thiếu tham số bắt buộc '{prop}'."));

    public static Guid? OptGuid(JsonElement args, string prop)
    {
        var raw = OptStr(args, prop);
        if (raw is null) return null;
        return Guid.TryParse(raw, out var g)
            ? g
            : throw new ErpException(PlatformErrors.InvalidField(prop, "mcp.invalid_guid", $"Tham số '{prop}' phải là UUID hợp lệ."));
    }

    public static Guid ReqGuid(JsonElement args, string prop)
        => OptGuid(args, prop) ?? throw new ErpException(PlatformErrors.InvalidField(prop, "mcp.invalid_argument", $"Thiếu tham số UUID bắt buộc '{prop}'."));

    public static DateOnly? OptDate(JsonElement args, string prop)
    {
        var raw = OptStr(args, prop);
        if (raw is null) return null;
        return DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : throw new ErpException(PlatformErrors.InvalidField(prop, "mcp.invalid_date", $"Tham số '{prop}' phải theo định dạng YYYY-MM-DD."));
    }

    public static DateOnly ReqDate(JsonElement args, string prop)
        => OptDate(args, prop) ?? throw new ErpException(PlatformErrors.InvalidField(prop, "mcp.invalid_argument", $"Thiếu tham số ngày bắt buộc '{prop}' (YYYY-MM-DD)."));

    public static readonly IReadOnlyList<McpToolProperty> LimitProp =
    [
        new("limit", "integer", "Số bản ghi tối đa cần trả về (1–200, mặc định 50).", false),
    ];

    /// <summary>Trang keyset chuẩn cho tool list: limit 1–100 (mặc định 50), cursor mờ, q tìm tiền tố mã/số chứng từ.</summary>
    public static PageRequest Page(JsonElement args)
        => PageRequest.Create(Limit(args, PageRequest.DefaultLimit, PageRequest.MaxLimit), OptStr(args, "cursor"), OptStr(args, "q"));

    public static readonly IReadOnlyList<McpToolProperty> PageProps =
    [
        new("limit", "integer", "Số bản ghi mỗi trang (1–100, mặc định 50).", false),
        new("cursor", "string", "Cursor trang kế tiếp lấy từ nextCursor của lần gọi trước.", false),
        new("q", "string", "Tìm theo tiền tố mã/số chứng từ (tối đa 64 ký tự).", false),
    ];
}
