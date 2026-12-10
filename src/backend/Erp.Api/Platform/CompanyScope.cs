using System.Security.Cryptography;
using System.Text;
using Erp.Api.Http;
using Erp.Api.Security;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Configuration;
using Erp.Core.Platform.Transactions;

namespace Erp.Api.Platform;

/// <summary>
/// Route base <c>/api/v1/tenants/{tenantId}/companies/{companyId}</c>: membership resolve → ExecutionScope trước mọi handler.
/// Không có membership/company ngoài scope → 404 (không lộ tồn tại, BLUEPRINT §5).
/// </summary>
public static class CompanyScope
{
    public const string BasePath = "/api/v1/tenants/{tenantId:guid}/companies/{companyId:guid}";

    public static RouteGroupBuilder MapTenantApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/tenants/{tenantId:guid}").RequireAuthorization();
        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (!Guid.TryParse(http.Request.RouteValues["tenantId"]?.ToString(), out var tenantId))
                throw new ErpException(PlatformErrors.NotFound("tenant"));
            var resolver = http.RequestServices.GetRequiredService<IMembershipResolver>();
            var scope = await resolver.ResolveTenantScopeAsync(http.User.ToAuthenticatedPrincipal(), tenantId,
                http.GetCorrelationId(), http.RequestAborted).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.NotFound("tenant"));
            http.RequestServices.GetRequiredService<IExecutionScopeAccessor>().Set(scope);
            return await next(context).ConfigureAwait(false);
        });
        return group;
    }

    public static RouteGroupBuilder MapCompanyApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(BasePath).RequireAuthorization();
        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var values = http.Request.RouteValues;
            if (!Guid.TryParse(values["tenantId"]?.ToString(), out var tenantId) || !Guid.TryParse(values["companyId"]?.ToString(), out var companyId))
            {
                throw new ErpException(PlatformErrors.NotFound("company"));
            }

            var resolver = http.RequestServices.GetRequiredService<IMembershipResolver>();
            var scope = await resolver.ResolveCompanyScopeAsync(http.User.ToAuthenticatedPrincipal(), tenantId, companyId, http.GetCorrelationId(), http.RequestAborted).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.NotFound("company"));
            http.RequestServices.GetRequiredService<IExecutionScopeAccessor>().Set(scope);
            return await next(context).ConfigureAwait(false);
        });
        group.WithMetadata(new CompanyScopedMetadata());
        return group;
    }

    /// <summary>GET {companyBase}/me/permissions — hợp đồng web PermissionSet; permissionVersion = hash tập quyền hiệu lực.</summary>
    public static RouteGroupBuilder MapMeEndpoints(this RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);
        group.MapGet("/me/permissions", async (HttpContext http, IPermissionService permissions, ITransactionRunner transactions, CancellationToken cancellationToken) =>
            {
                var effective = (await transactions.ReadAsync(permissions.GetEffectiveAsync, cancellationToken).ConfigureAwait(false)).Order(StringComparer.Ordinal).ToList();
                var version = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', effective))))[..16];
                http.Response.Headers.CacheControl = "no-store";
                return TypedResults.Ok(new PermissionSetResponse(effective, version));
            })
            .WithName("GetMyPermissions")
            .WithTags("Session")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/me/display-settings", async (IConfigRegistry registry, ITransactionRunner transactions, CancellationToken cancellationToken) =>
                TypedResults.Ok(await transactions.ReadAsync(async ct => new DisplaySettingsResponse(
                    await registry.GetEffectiveAsync(ConfigCatalog.Density, ct).ConfigureAwait(false),
                    await registry.GetEffectiveAsync(ConfigCatalog.Locale, ct).ConfigureAwait(false)), cancellationToken).ConfigureAwait(false)))
            .WithName("GetMyDisplaySettings")
            .WithTags("Session")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
        return group;
    }
}

public sealed record CompanyScopedMetadata;

public sealed record PermissionSetResponse(IReadOnlyList<string> Permissions, string PermissionVersion);
public sealed record DisplaySettingsResponse(string Density, string Locale);
