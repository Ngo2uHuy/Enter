using Erp.Api.Http;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Foundation;

namespace Erp.Api.Platform;

public sealed record ProvisionTenantRequest(string ProvisioningKey, string Code, string Name, string PlanId, string HomeRegion, string OwnerEmail, string? OwnerDisplayName);
public sealed record ConfigureEntitlementRequest(string PlanCode, int MaxUsers, int MaxCompanies, int MaxStorageGb, int ApiRpmLimit, IReadOnlyList<string> EnabledModules, int GraceDays, DateTimeOffset? GraceUntil, string State, string Reason);
public sealed record CreateGroupRequest(string Code, string Name, string ReportingCurrency);
public sealed record CreateLegalEntityRequest(Guid? GroupId, string Code, string LegalName, string? TaxRegistration, string CountryCode, string FunctionalCurrency, string Timezone, int FiscalYearStartMonth, string AccountingRegime);
public sealed record ProposeLegalEntityChangeRequest(string LegalName, string? TaxRegistration, string FunctionalCurrency, string AccountingRegime, string Reason);

[Capability("FND-01")]
[Capability("FND-02")]
[Capability("FND-06")]
public static class FoundationEndpoints
{
    public static IEndpointRouteBuilder MapPlatformFoundation(this IEndpointRouteBuilder app)
    {
        var platform = app.MapGroup("/api/v1/platform").RequireAuthorization().WithTags("Platform");
        platform.AddEndpointFilter(async (ctx, next) =>
        {
            if (!ctx.HttpContext.User.FindAll("erp_platform_role").Any(c => string.Equals(c.Value, "PlatformOperator", StringComparison.Ordinal)))
                throw new ErpException(PlatformErrors.Forbidden("platform.operator"));
            return await next(ctx).ConfigureAwait(false);
        });
        platform.MapPost("/tenants", async (HttpContext http, TenantAdministration handler, ProvisionTenantRequest b, CancellationToken ct) =>
        {
            var res = await handler.ProvisionAsync(new(b.ProvisioningKey, b.Code, b.Name, b.PlanId, b.HomeRegion, b.OwnerEmail, b.OwnerDisplayName), http.GetCorrelationId(), ct).ConfigureAwait(false);
            http.Response.SetETag(res.Tenant.Version);
            return res.CreatedNew ? Results.Created($"/api/v1/tenants/{res.Tenant.Id:D}/foundation/tenant", res) : Results.Ok(res);
        }).WithName("ProvisionTenant");
        platform.MapPost("/tenants/{tenantId:guid}/suspend", async (HttpContext http, TenantAdministration handler, Guid tenantId, IamReasonRequest b, CancellationToken ct) =>
        {
            var res = await handler.SuspendAsync(tenantId, http.Request.RequireIfMatch(), b.Reason, http.GetCorrelationId(), ct).ConfigureAwait(false);
            http.Response.SetETag(res.Version);
            return TypedResults.Ok(res);
        }).WithName("SuspendTenant").WithEntityVersion(true);
        platform.MapPut("/tenants/{tenantId:guid}/entitlement", async (HttpContext http, TenantAdministration handler, Guid tenantId, ConfigureEntitlementRequest b, CancellationToken ct) =>
        {
            var res = await handler.ConfigureEntitlementAsync(tenantId, new(http.Request.RequireIfMatch(), b.PlanCode, b.MaxUsers, b.MaxCompanies, b.MaxStorageGb, b.ApiRpmLimit, b.EnabledModules, b.GraceDays, b.GraceUntil, b.State, b.Reason), http.GetCorrelationId(), ct).ConfigureAwait(false);
            http.Response.SetETag(res.Version);
            return TypedResults.Ok(res);
        }).WithName("ConfigureTenantEntitlement").WithEntityVersion(true);
        return app;
    }

    public static RouteGroupBuilder MapTenantFoundation(this RouteGroupBuilder tenant)
    {
        var fnd = tenant.MapGroup("/foundation").WithTags("Foundation");
        fnd.MapGet("/tenant", async (HttpContext http, TenantAdministration h, CancellationToken ct) => { var r = await h.GetTenantAsync(ct).ConfigureAwait(false); http.Response.SetETag(r.Version); return TypedResults.Ok(r); }).WithName("GetTenantInfo").WithEntityVersion();
        fnd.MapGet("/entitlement", async (HttpContext http, TenantAdministration h, CancellationToken ct) => { var r = await h.GetEntitlementAsync(ct).ConfigureAwait(false); http.Response.SetETag(r.Version); return TypedResults.Ok(r); }).WithName("GetTenantEntitlement").WithEntityVersion();
        fnd.MapGet("/groups", async (LegalEntityAdministration h, string? afterCode, int? limit, CancellationToken ct) => { var s = limit ?? 50; var items = await h.ListGroupsAsync(afterCode, s, ct).ConfigureAwait(false); return TypedResults.Ok(new IamPage<EntityGroup>(items, items.Count == s ? items[^1].Code : null)); }).WithName("ListEntityGroups");
        fnd.MapPost("/groups", async (HttpContext http, LegalEntityAdministration h, CreateGroupRequest b, CancellationToken ct) => { var r = await h.CreateGroupAsync(new(b.Code, b.Name, b.ReportingCurrency), ct).ConfigureAwait(false); http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r); }).WithName("CreateEntityGroup").RequireIdempotency("fnd.group.create").WithEntityVersion();
        fnd.MapGet("/legal-entities", async (LegalEntityAdministration h, string? afterCode, int? limit, CancellationToken ct) => { var s = limit ?? 50; var items = await h.ListAsync(afterCode, s, ct).ConfigureAwait(false); return TypedResults.Ok(new IamPage<LegalEntity>(items, items.Count == s ? items[^1].Code : null)); }).WithName("ListLegalEntities");
        fnd.MapPost("/legal-entities", async (HttpContext http, LegalEntityAdministration h, CreateLegalEntityRequest b, CancellationToken ct) => { var r = await h.CreateAsync(new(b.GroupId, b.Code, b.LegalName, b.TaxRegistration, b.CountryCode, b.FunctionalCurrency, b.Timezone, b.FiscalYearStartMonth, b.AccountingRegime), ct).ConfigureAwait(false); http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r); }).WithName("CreateLegalEntity").RequireIdempotency("fnd.legal_entity.create").WithEntityVersion();
        fnd.MapGet("/legal-entities/{companyId:guid}/changes", async (LegalEntityAdministration h, Guid companyId, int? limit, CancellationToken ct) => TypedResults.Ok(new IamPage<LegalEntityChange>(await h.ListChangesAsync(companyId, limit ?? 50, ct).ConfigureAwait(false), null))).WithName("ListLegalEntityChanges");
        fnd.MapPost("/legal-entities/{companyId:guid}/changes", async (HttpContext http, LegalEntityAdministration h, Guid companyId, ProposeLegalEntityChangeRequest b, CancellationToken ct) => { var r = await h.ProposeChangeAsync(new(companyId, http.Request.RequireIfMatch(), b.LegalName, b.TaxRegistration, b.FunctionalCurrency, b.AccountingRegime, b.Reason), ct).ConfigureAwait(false); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r); }).WithName("ProposeLegalEntityChange").RequireIdempotency("fnd.legal_entity.propose").WithEntityVersion(true);
        fnd.MapPost("/legal-entities/{companyId:guid}/changes/{changeId:guid}/approve", async (HttpContext http, LegalEntityAdministration h, Guid companyId, Guid changeId, IamReviewRequest b, CancellationToken ct) => { var r = await h.ApproveChangeAsync(companyId, new(changeId, http.Request.RequireIfMatch(), b.Checksum, b.Reason), ct).ConfigureAwait(false); http.Response.SetETag(r.Version); return TypedResults.Ok(r); }).WithName("ApproveLegalEntityChange").RequireIdempotency("fnd.legal_entity.approve").WithEntityVersion(true);
        fnd.ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(412).ProducesProblem(422).ProducesProblem(428);
        return tenant;
    }
}
