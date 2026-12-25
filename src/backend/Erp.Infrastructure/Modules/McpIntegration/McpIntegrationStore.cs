using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.McpIntegration.Application;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.McpIntegration;

public sealed class McpIntegrationStore(ErpDbContext db, ErpInfrastructureOptions options, IExecutionScopeAccessor scopes) : IMcpIntegrationStore
{
    public async Task<IReadOnlyList<McpClientTokenDto>> ListTokensAsync(CancellationToken ct)
        => await db.QueryAsync(
            "SELECT id,name,token_prefix,allowed_scopes,expires_at,revoked_at,last_used_at,created_by,created_at,row_version "
            + "FROM integration.mcp_client_token WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 100",
            ReadToken, ct, C()).ConfigureAwait(false);

    public async Task InsertTokenAsync(McpClientTokenDto d, string tokenHash, CancellationToken ct)
    {
        await db.ExecuteAsync(
            "INSERT INTO integration.mcp_client_token (tenant_id,company_id,id,name,token_prefix,token_hash,allowed_scopes,expires_at,created_by,created_at) "
            + "VALUES (@tenant,@company,@id,@name,@prefix,@hash,@scopes,@exp,@by,@at)",
            ct,
            C(
                new SqlParam("id", d.Id),
                new SqlParam("name", d.Name),
                new SqlParam("prefix", d.TokenPrefix),
                new SqlParam("hash", tokenHash),
                new SqlParam("scopes", d.AllowedScopes.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Text),
                new SqlParam("exp", d.ExpiresAt, NpgsqlDbType.TimestampTz),
                new SqlParam("by", d.CreatedBy),
                new SqlParam("at", d.CreatedAt, NpgsqlDbType.TimestampTz))).ConfigureAwait(false);

        await db.ExecuteAsync(
            "INSERT INTO integration.mcp_token_directory (token_hash,token_id,tenant_id,company_id,created_at) VALUES (@hash,@id,@tenant,@company,@at)",
            ct,
            C(
                new SqlParam("hash", tokenHash),
                new SqlParam("id", d.Id),
                new SqlParam("at", d.CreatedAt, NpgsqlDbType.TimestampTz))).ConfigureAwait(false);
    }

    public async Task<McpClientTokenDto?> RevokeTokenAsync(Guid id, Guid revokedBy, long expectedVersion, CancellationToken ct)
    {
        var updated = await db.QuerySingleOrDefaultAsync(
            "UPDATE integration.mcp_client_token SET revoked_at=COALESCE(revoked_at, now()), revoked_by=@by, row_version=row_version+1 "
            + "WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver "
            + "RETURNING id,name,token_prefix,allowed_scopes,expires_at,revoked_at,last_used_at,created_by,created_at,row_version",
            ReadToken,
            ct,
            C(new SqlParam("id", id), new SqlParam("by", revokedBy), new SqlParam("ver", expectedVersion))).ConfigureAwait(false);
        if (updated is null)
        {
            var exists = await db.QuerySingleOrDefaultAsync(
                "SELECT 1 FROM integration.mcp_client_token WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
                r => r.GetInt32(0), ct, C(new SqlParam("id", id))).ConfigureAwait(false);
            if (exists == 1) throw new ErpException(PlatformErrors.VersionMismatch());
            return null;
        }

        await db.ExecuteAsync("DELETE FROM integration.mcp_token_directory WHERE token_id=@id", ct, new SqlParam("id", id)).ConfigureAwait(false);
        return updated;
    }

    public async Task<IReadOnlyList<McpAuditLogDto>> ListAuditLogsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT id,token_id,token_prefix,rpc_method,tool_name,status,error_code,duration_ms,correlation_id,created_at "
            + "FROM integration.mcp_audit_log WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            r => new McpAuditLogDto(
                r.GetGuid(0),
                r.GetGuid(1),
                r.GetString(2),
                r.GetString(3),
                r.IsDBNull(4) ? null : r.GetString(4),
                r.GetString(5),
                r.IsDBNull(6) ? null : r.GetString(6),
                r.GetInt32(7),
                r.GetString(8),
                r.GetFieldValue<DateTimeOffset>(9)),
            ct,
            C(new SqlParam("lim", limit))).ConfigureAwait(false);

    public async Task InsertAuditLogAsync(Guid tenantId, Guid companyId, McpAuditLogDto log, CancellationToken ct)
    {
        var auditScope = ExecutionScope.ForTenantService(new TenantId(tenantId), "mcp-audit", log.CorrelationId, new CompanyId(companyId));
        using (db.UseBootstrapScope(auditScope))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
            await db.ExecuteAsync(
                "INSERT INTO integration.mcp_audit_log (tenant_id,company_id,id,token_id,token_prefix,rpc_method,tool_name,status,error_code,duration_ms,correlation_id,created_at) "
                + "VALUES (@tenant,@company,@id,@tid,@pfx,@mtd,@tool,@st,@err,@dur,@corr,@at)",
                ct,
                new SqlParam("tenant", tenantId),
                new SqlParam("company", companyId),
                new SqlParam("id", log.Id),
                new SqlParam("tid", log.TokenId),
                new SqlParam("pfx", log.TokenPrefix),
                new SqlParam("mtd", log.RpcMethod),
                new SqlParam("tool", log.ToolName, NpgsqlDbType.Text),
                new SqlParam("st", log.Status),
                new SqlParam("err", log.ErrorCode, NpgsqlDbType.Text),
                new SqlParam("dur", log.DurationMs),
                new SqlParam("corr", log.CorrelationId),
                new SqlParam("at", log.CreatedAt, NpgsqlDbType.TimestampTz)).ConfigureAwait(false);
            await tx.CommitAsync(ct).ConfigureAwait(false);
        }
    }

    public async Task<ResolvedMcpToken?> AuthenticateHashAsync(string tokenHash, string correlationId, CancellationToken ct)
    {
        (Guid TokenId, Guid TenantId, Guid CompanyId)? dir;
        var cellScope = ExecutionScope.ForCell(options.CellId, "mcp-auth", correlationId);
        using (db.UseBootstrapScope(cellScope))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
            dir = await db.QuerySingleOrDefaultAsync<(Guid, Guid, Guid)?>(
                "SELECT token_id, tenant_id, company_id FROM integration.mcp_token_directory WHERE token_hash=@hash",
                r => ((Guid, Guid, Guid)?)(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2)),
                ct,
                new SqlParam("hash", tokenHash)).ConfigureAwait(false);
            await tx.CommitAsync(ct).ConfigureAwait(false);
        }

        if (dir is null) return null;

        var (tokenId, tenantId, companyId) = dir.Value;
        var companyBootstrap = ExecutionScope.ForTenantService(new TenantId(tenantId), "mcp-auth", correlationId, new CompanyId(companyId));
        using (db.UseBootstrapScope(companyBootstrap))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
            var row = await db.QuerySingleOrDefaultAsync<(string StoredHash, Guid CreatedBy, string Name, string Prefix, string[] Scopes)?>(
                "SELECT token_hash, created_by, name, token_prefix, allowed_scopes "
                + "FROM integration.mcp_client_token "
                + "WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND revoked_at IS NULL AND (expires_at IS NULL OR expires_at > now())",
                r => ((string, Guid, string, string, string[])?)(r.GetString(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetFieldValue<string[]>(4)),
                ct,
                new SqlParam("tenant", tenantId),
                new SqlParam("company", companyId),
                new SqlParam("id", tokenId)).ConfigureAwait(false);

            if (row is null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(row.Value.StoredHash), Encoding.UTF8.GetBytes(tokenHash)))
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
                return null;
            }

            await db.ExecuteAsync(
                "UPDATE integration.mcp_client_token SET last_used_at=now() WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
                ct,
                new SqlParam("tenant", tenantId),
                new SqlParam("company", companyId),
                new SqlParam("id", tokenId)).ConfigureAwait(false);
            await tx.CommitAsync(ct).ConfigureAwait(false);

            return new ResolvedMcpToken(tokenId, tenantId, companyId, row.Value.CreatedBy, row.Value.Name, row.Value.Prefix, row.Value.Scopes);
        }
    }

    public async Task<McpCompanyOverviewDto?> GetCompanyOverviewAsync(CancellationToken ct)
    {
        var company = await db.QuerySingleOrDefaultAsync<(string Code, string Name, string Currency)?>(
            "SELECT code, legal_name, functional_currency FROM platform.company WHERE tenant_id=@tenant AND id=@company",
            r => ((string, string, string)?)(r.GetString(0), r.GetString(1), r.GetString(2)),
            ct,
            C()).ConfigureAwait(false);
        if (company is null) return null;

        var branches = await db.QueryAsync(
            "SELECT id, code, name, state FROM platform.branch WHERE tenant_id=@tenant AND company_id=@company ORDER BY code",
            r => new McpBranchItemDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3)),
            ct,
            C()).ConfigureAwait(false);

        return new McpCompanyOverviewDto(
            scopes.Current.RequiredTenant.Value,
            scopes.Current.RequiredCompany.Value,
            company.Value.Code,
            company.Value.Name,
            company.Value.Currency,
            branches);
    }

    private static McpClientTokenDto ReadToken(DbDataReader r) => new(
        r.GetGuid(0),
        r.GetString(1),
        r.GetString(2),
        r.GetFieldValue<string[]>(3),
        r.IsDBNull(4) ? null : r.GetFieldValue<DateTimeOffset>(4),
        r.IsDBNull(5) ? null : r.GetFieldValue<DateTimeOffset>(5),
        r.IsDBNull(6) ? null : r.GetFieldValue<DateTimeOffset>(6),
        r.GetGuid(7),
        r.GetFieldValue<DateTimeOffset>(8),
        r.GetInt64(9));

    private SqlParam[] C(params SqlParam[] extra) =>
        [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
}

public static class McpIntegrationInfrastructureModule
{
    public static IServiceCollection AddMcpIntegrationModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, McpIntegrationPermissionModule>();
        services.AddScoped<IMcpIntegrationStore, McpIntegrationStore>();
        services.AddScoped<McpIntegrationService>();
        services.AddScoped<IMcpToolProvider, McpWorkspaceToolProvider>();
        return services;
    }
}
