using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Erp.Api.Http;
using Erp.Api.Modules.Assets;
using Erp.Api.Modules.Cutover;
using Erp.Api.Modules.Document;
using Erp.Api.Modules.Finance;
using Erp.Api.Modules.Inventory;
using Erp.Api.Modules.MasterData;
using Erp.Api.Modules.Payables;
using Erp.Api.Modules.Purchasing;
using Erp.Api.Modules.Receivables;
using Erp.Api.Modules.Sales;
using Erp.Api.Modules.Tax;
using Erp.Api.Modules.Treasury;
using Erp.Api.Modules.Workflow;
using Erp.Api.Platform;
using Erp.Api.Security;
using Microsoft.AspNetCore.DataProtection;

namespace Erp.Api;

/// <summary>Composition root HTTP: thứ tự middleware cố định — correlation → lỗi → header bảo mật → authn → CSRF → rate limit → authz → endpoint.</summary>
public static class ApiComposition
{
    public static IServiceCollection AddErpApi(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            // Lỗi do framework sinh (404 route, 405...) cũng mang code/correlationId như lỗi nghiệp vụ.
            context.ProblemDetails.Extensions.TryAdd("code", "platform.http." + (context.ProblemDetails.Status ?? 500).ToString(CultureInfo.InvariantCulture));
            context.ProblemDetails.Extensions.TryAdd("correlationId", context.HttpContext.GetCorrelationId());
        });
        services.AddExceptionHandler<ErpExceptionHandler>();
        services.AddDataProtection().SetApplicationName("erp");
        services.AddSingleton<CsrfTokens>();
        services.AddBffAuthentication(configuration);

        var permitPerMinute = configuration.GetValue("RateLimit:PermitPerMinute", 600);
        services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.User.FindFirstValue("sub") ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = permitPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.OnRejected = async (context, cancellationToken) =>
            {
                var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var value) ? value : TimeSpan.FromSeconds(60);
                await ProblemResults.WriteAsync(
                    context.HttpContext,
                    new Erp.BuildingBlocks.Errors.ErpError("platform.rate_limited", Erp.BuildingBlocks.Errors.ErrorKind.RateLimited, "Quá nhiều yêu cầu.", null, retryAfter)).ConfigureAwait(false);
            };
        });

        services.AddOpenApi("v1", options =>
        {
            options.AddOperationTransformer<ErpOpenApiTransformer>();
            options.AddDocumentTransformer<ErpOpenApiTransformer>();
        });
        return services;
    }

    public static WebApplication UseErpApi(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseCorrelationId();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UseSecurityHeaders();
        app.UseJsonRequestBuffering();
        app.UseAuthentication();
        app.UseBffCsrf();
        app.UseRateLimiter();
        app.UseAuthorization();

        app.MapOpenApi("/openapi/{documentName}.json");
        app.MapBffEndpoints();
        app.MapBffInvitationEndpoints();
        app.MapPlatformFoundation();
        app.MapTenantApi().MapConfigurationEndpoints("Tenant").MapTenantSecretReferences().MapIamAdministration().MapInvitationAdministration().MapSessionAdministration().MapTenantFoundation().MapTenantGovernance().MapTenantMasterData().MapTenantOperations();
        app.MapCompanyApi()
            .MapMeEndpoints()
            .MapConfigurationEndpoints("Company")
            .MapCompanyConfigSnapshots()
            .MapCompanyFoundation()
            .MapCompanyGovernance()
            .MapCompanyMasterData()
            .MapCompanyWorkflow()
            .MapCompanyDocuments()
            .MapFinanceFoundation()
            .MapFinanceOperations()
            .MapFinanceReportingAndClose()
            .MapFinanceTranslationAndProvisions()
            .MapFinanceEndpoints()
            .MapCompanyTax()
            .MapCompanyCutover()
            .MapCompanyReceivables()
            .MapCompanyPayables()
            .MapCompanyTreasury()
            .MapCompanyAssets()
            .MapCompanyInventory()
            .MapCompanyPurchasing()
            .MapCompanySales()
            .MapCompanyWorkspace();
        return app;
    }

    private static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            var path = context.Request.Path;
            if (path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) || path.StartsWithSegments("/bff", StringComparison.OrdinalIgnoreCase))
            {
                headers.CacheControl = "no-store";
            }

            return next(context);
        });
}
