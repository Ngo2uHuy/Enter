using System.Security.Cryptography;
using System.Text;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.McpIntegration.Application;

public static class McpPermissions
{
    public static readonly PermissionKey View = new("int.mcp.view");
    public static readonly PermissionKey Manage = new("int.mcp.manage");
}

public interface IMcpIntegrationStore
{
    Task<IReadOnlyList<McpClientTokenDto>> ListTokensAsync(CancellationToken ct);
    Task InsertTokenAsync(McpClientTokenDto dto, string tokenHash, CancellationToken ct);
    Task<McpClientTokenDto?> RevokeTokenAsync(Guid id, Guid revokedBy, long expectedVersion, CancellationToken ct);
    Task<IReadOnlyList<McpAuditLogDto>> ListAuditLogsAsync(int limit, CancellationToken ct);
    Task InsertAuditLogAsync(Guid tenantId, Guid companyId, McpAuditLogDto log, CancellationToken ct);
    Task<ResolvedMcpToken?> AuthenticateHashAsync(string tokenHash, string correlationId, CancellationToken ct);
    Task<McpCompanyOverviewDto?> GetCompanyOverviewAsync(CancellationToken ct);
}

public sealed class McpIntegrationPermissionModule : IPermissionModule
{
    public string ModuleCode => "INT";

    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(McpPermissions.Manage, "INT-02", "Tạo và thu hồi MCP Server API token theo phạm vi công ty", true),
        new(McpPermissions.View, "INT-02", "Xem danh sách MCP Server API token và nhật ký gọi công cụ", false),
    ];

    public IEnumerable<SodRule> SodRules => [];
}

[Capability("INT-02")]
public sealed class McpIntegrationService(
    IMcpIntegrationStore store,
    IPermissionService perms,
    ITransactionRunner tx,
    IdempotencyCompletion idempotency,
    IIdGenerator ids,
    IExecutionScopeAccessor scopes,
    IClock clock)
{
    public const string TokenPrefixLiteral = "erp_mcp_";

    public Task<IReadOnlyList<McpClientTokenDto>> ListTokensAsync(CancellationToken ct)
        => tx.ReadAsync(async token =>
        {
            await perms.RequireAsync(McpPermissions.View, token).ConfigureAwait(false);
            return await store.ListTokensAsync(token).ConfigureAwait(false);
        }, ct);

    public Task<CreatedMcpTokenDto> CreateTokenAsync(string name, IReadOnlyList<string> allowedScopes, int? expiresInDays, CancellationToken ct)
        => tx.ExecuteAsync(async token =>
        {
            await perms.RequireAsync(McpPermissions.Manage, token).ConfigureAwait(false);
            var trimmedName = name?.Trim() ?? string.Empty;
            if (trimmedName.Length is < 1 or > 128)
                throw new ErpException(PlatformErrors.InvalidField("name", "int.mcp.invalid_name", "Tên MCP token phải từ 1 đến 128 ký tự."));

            var cleanScopes = (allowedScopes ?? [])
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToList();

            if (cleanScopes.Count == 0 || cleanScopes.Any(s => !McpScopes.All.Contains(s)))
                throw new ErpException(PlatformErrors.InvalidField("allowedScopes", "int.mcp.invalid_scopes", "Phạm vi quyền MCP không hợp lệ hoặc bị bỏ trống."));

            if (expiresInDays is < 1 or > 365)
                throw new ErpException(PlatformErrors.InvalidField("expiresInDays", "int.mcp.invalid_expiry", "Thời hạn token phải từ 1 đến 365 ngày."));

            var rawBytes = RandomNumberGenerator.GetBytes(32);
            var secretPart = Convert.ToBase64String(rawBytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
            var plaintext = TokenPrefixLiteral + secretPart;
            var prefix = plaintext[..Math.Min(16, plaintext.Length)];
            var hash = ComputeSha256Hex(plaintext);
            var now = clock.UtcNow;
            DateTimeOffset? expiresAt = expiresInDays.HasValue ? now.AddDays(expiresInDays.Value) : null;

            var dto = new McpClientTokenDto(
                ids.NewId(),
                trimmedName,
                prefix,
                cleanScopes,
                expiresAt,
                null,
                null,
                scopes.Current.RequiredUser.Value,
                now,
                1);

            await store.InsertTokenAsync(dto, hash, token).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "int.mcp_token", dto.Id, 1, null, null, null, null), token).ConfigureAwait(false);
            return new CreatedMcpTokenDto(dto, plaintext);
        }, ct);

    public Task<McpClientTokenDto> RevokeTokenAsync(Guid id, long expectedVersion, CancellationToken ct)
        => tx.ExecuteAsync(async token =>
        {
            await perms.RequireAsync(McpPermissions.Manage, token).ConfigureAwait(false);
            var updated = await store.RevokeTokenAsync(id, scopes.Current.RequiredUser.Value, expectedVersion, token).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.NotFound("mcp_token"));
            await idempotency.CompleteAsync(new(200, "int.mcp_token", updated.Id, updated.Version, null, null, null, null), token).ConfigureAwait(false);
            return updated;
        }, ct);

    public Task<IReadOnlyList<McpAuditLogDto>> ListAuditLogsAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async token =>
        {
            await perms.RequireAsync(McpPermissions.View, token).ConfigureAwait(false);
            return await store.ListAuditLogsAsync(Math.Clamp(limit, 1, 200), token).ConfigureAwait(false);
        }, ct);

    public Task<ResolvedMcpToken?> AuthenticateBearerAsync(string rawToken, string correlationId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken) || !rawToken.StartsWith(TokenPrefixLiteral, StringComparison.Ordinal))
            return Task.FromResult<ResolvedMcpToken?>(null);
        var hash = ComputeSha256Hex(rawToken.Trim());
        return store.AuthenticateHashAsync(hash, correlationId, ct);
    }

    public Task RecordAuditAsync(Guid tenantId, Guid companyId, Guid tokenId, string tokenPrefix, string rpcMethod, string? toolName, string status, string? errorCode, int durationMs, string correlationId, CancellationToken ct)
    {
        var entry = new McpAuditLogDto(
            ids.NewId(),
            tokenId,
            tokenPrefix,
            rpcMethod,
            toolName,
            status,
            errorCode,
            Math.Max(0, durationMs),
            correlationId,
            clock.UtcNow);
        return store.InsertAuditLogAsync(tenantId, companyId, entry, ct);
    }

    public Task<McpCompanyOverviewDto?> GetCompanyOverviewAsync(CancellationToken ct)
        => tx.ReadAsync(store.GetCompanyOverviewAsync, ct);

    public static string ComputeSha256Hex(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
    }
}
