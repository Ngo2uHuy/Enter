using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Foundation;

namespace Erp.Api.Platform;

public sealed record SaveOrgUnitRequest(string Code, string Name, string UnitType, Guid? ParentId, string? TaxRegistration, string State, DateOnly EffectiveFrom, DateOnly? EffectiveTo);
public sealed record SaveWarehouseRequest(string Code, string Name, Guid? OrgUnitId, string WarehouseType, bool AllowNegativeStock, string State);
public sealed record CreateLocationRequest(string Code, string Name, string LocationType);

[Capability("FND-03")]
[Capability("FND-04")]
[Capability("FND-05")]
public static class FoundationCompanyEndpoints
{
    public static RouteGroupBuilder MapCompanyFoundation(this RouteGroupBuilder company)
    {
        var fnd = company.MapGroup("/foundation").WithTags("Foundation");
        fnd.MapGet("/org-units", async (OrgUnitAdministration h, DateOnly? asOf, string? afterCode, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListOrgUnitsAsync(asOf, afterCode, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<OrgUnit>(items, items.Count == s ? items[^1].Code : null));
        }).WithName("ListOrgUnits");
        fnd.MapPost("/org-units", async (HttpContext http, OrgUnitAdministration h, SaveOrgUnitRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveOrgUnitAsync(new(null, null, b.Code, b.Name, b.UnitType, b.ParentId, b.TaxRegistration, b.State, b.EffectiveFrom, b.EffectiveTo), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateOrgUnit").RequireIdempotency("fnd.org_unit.create").WithEntityVersion();
        fnd.MapPut("/org-units/{orgUnitId:guid}", async (HttpContext http, OrgUnitAdministration h, Guid orgUnitId, SaveOrgUnitRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveOrgUnitAsync(new(orgUnitId, http.Request.RequireIfMatch(), b.Code, b.Name, b.UnitType, b.ParentId, b.TaxRegistration, b.State, b.EffectiveFrom, b.EffectiveTo), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("UpdateOrgUnit").RequireIdempotency("fnd.org_unit.edit").WithEntityVersion(true);

        fnd.MapGet("/warehouses", async (WarehouseAdministration h, string? afterCode, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListWarehousesAsync(afterCode, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<Warehouse>(items, items.Count == s ? items[^1].Code : null));
        }).WithName("ListWarehouses");
        fnd.MapPost("/warehouses", async (HttpContext http, WarehouseAdministration h, SaveWarehouseRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveWarehouseAsync(new(null, null, b.Code, b.Name, b.OrgUnitId, b.WarehouseType, b.AllowNegativeStock, b.State), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateWarehouse").RequireIdempotency("fnd.warehouse.create").WithEntityVersion();
        fnd.MapPut("/warehouses/{warehouseId:guid}", async (HttpContext http, WarehouseAdministration h, Guid warehouseId, SaveWarehouseRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveWarehouseAsync(new(warehouseId, http.Request.RequireIfMatch(), b.Code, b.Name, b.OrgUnitId, b.WarehouseType, b.AllowNegativeStock, b.State), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("UpdateWarehouse").RequireIdempotency("fnd.warehouse.edit").WithEntityVersion(true);
        fnd.MapGet("/warehouses/{warehouseId:guid}/locations", async (WarehouseAdministration h, Guid warehouseId, string? afterCode, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListLocationsAsync(warehouseId, afterCode, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<WarehouseLocation>(items, items.Count == s ? items[^1].Code : null));
        }).WithName("ListWarehouseLocations");
        fnd.MapPost("/warehouses/{warehouseId:guid}/locations", async (HttpContext http, WarehouseAdministration h, Guid warehouseId, CreateLocationRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateLocationAsync(new(warehouseId, b.Code, b.Name, b.LocationType), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateWarehouseLocation").RequireIdempotency("fnd.warehouse_location.create").WithEntityVersion();

        fnd.MapGet("/memberships", async (OrgUnitAdministration h, Guid? afterId, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListCompanyMembersAsync(afterId, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<CompanyMemberView>(items, items.Count == s ? items[^1].MembershipId.ToString() : null));
        }).WithName("ListCompanyMemberships");
        fnd.ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(412).ProducesProblem(422).ProducesProblem(428);
        return company;
    }
}
