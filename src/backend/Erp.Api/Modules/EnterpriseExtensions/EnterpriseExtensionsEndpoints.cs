using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.EnterpriseExtensions.Application;

namespace Erp.Api.Modules.EnterpriseExtensions;

public sealed record RegisterPlacementRequest(string CellCode, string RegionCode, int RetentionMonths, bool LegalHoldActive);
public sealed record TransitionPlacementRequest(long ExpectedRoutingVersion, string TargetStatus);
public sealed record RequestBreakGlassRequest(Guid GranteeUserId, string PermissionKey, string Reason, int DurationMinutes);
public sealed record CreateEnterpriseLedgerRequest(string CapabilityId, string DomainKind, string ReferenceNo, string CurrencyCode, string PrincipalAmount, string AdjustmentAmount);

[Capability("FND-08"), Capability("IAM-09"), Capability("FIN-13"), Capability("TAX-13")]
public static class EnterpriseExtensionsEndpoints
{
    public static RouteGroupBuilder MapTenantEnterpriseExtensions(this RouteGroupBuilder tenant)
    {
        var g = tenant.MapGroup("/enterprise").WithTags("EnterprisePlacement");
        g.MapGet("/placements", async (EnterpriseExtensionsService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPlacementsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCellPlacements");
        g.MapPost("/placements", async (HttpContext http, EnterpriseExtensionsService h, RegisterPlacementRequest b, CancellationToken ct) =>
        {
            var r = await h.RegisterPlacementAsync(b.CellCode, b.RegionCode, b.RetentionMonths, b.LegalHoldActive, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RegisterCellPlacement").RequireIdempotency("ent.placement.create").WithEntityVersion();
        g.MapPost("/placements/{id:guid}/transition", async (HttpContext http, EnterpriseExtensionsService h, Guid id, TransitionPlacementRequest b, CancellationToken ct) =>
        {
            var r = await h.TransitionPlacementAsync(id, http.Request.RequireIfMatch(), b.ExpectedRoutingVersion, b.TargetStatus, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("TransitionCellPlacement").RequireIdempotency("ent.placement.transition").WithEntityVersion(true);
        return tenant;
    }

    public static RouteGroupBuilder MapCompanyEnterpriseExtensions(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/enterprise").WithTags("EnterpriseExtensions");
        g.MapPost("/break-glass", async (HttpContext http, EnterpriseExtensionsService h, RequestBreakGlassRequest b, CancellationToken ct) =>
        {
            var r = await h.RequestBreakGlassAsync(b.GranteeUserId, b.PermissionKey, b.Reason, b.DurationMinutes, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RequestBreakGlass").RequireIdempotency("ent.break_glass.request").WithEntityVersion();
        g.MapPost("/break-glass/{id:guid}/approve", async (HttpContext http, EnterpriseExtensionsService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveBreakGlassAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveBreakGlass").RequireIdempotency("ent.break_glass.approve").WithEntityVersion(true);
        g.MapGet("/ledger-items", async (EnterpriseExtensionsService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListLedgerItemsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListEnterpriseLedgerItems");
        g.MapPost("/ledger-items", async (HttpContext http, EnterpriseExtensionsService h, CreateEnterpriseLedgerRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateLedgerItemAsync(b.CapabilityId, b.DomainKind, b.ReferenceNo, b.CurrencyCode, b.PrincipalAmount, b.AdjustmentAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateEnterpriseLedgerItem").RequireIdempotency("ent.ledger_item.create").WithEntityVersion();
        return company;
    }
}
