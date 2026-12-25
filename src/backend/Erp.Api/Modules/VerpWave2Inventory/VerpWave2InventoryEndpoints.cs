using Erp.Api.Http;
using Erp.BuildingBlocks.Paging;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpWave2Inventory.Application;
using Erp.Core.Modules.VerpWave2Inventory.Contracts;

namespace Erp.Api.Modules.VerpWave2Inventory;

public sealed record CreateBomRequest(string BomCode, string ParentItemCode, string BaseOutputQty, IReadOnlyList<BomLineDto> Lines);
public sealed record CreateStockReqRequest(string ReqNo, string ReqKind, string WarehouseCode, string ItemCode, string RequestedQty);
public sealed record FulfillStockReqRequest(string AddQty);
public sealed record CreateZoneBinRequest(string WarehouseCode, string ZoneCode, string AisleCode, string RackCode, string BinCode, string MaxCapacityQty);
public sealed record CreateStockTakeRequest(string TakeNo, string PeriodYm, string WarehouseCode, string ZoneCode, string ItemCode, string BookQty, string CountedQty);

[Capability("INV-02"), Capability("INV-05"), Capability("WMS-01")]
public static class VerpWave2InventoryEndpoints
{
    public static RouteGroupBuilder MapCompanyVerpWave2Inventory(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/inv-suite").WithTags("VerpWave2Inventory");

        g.MapGet("/boms", async (VerpWave2InventoryService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListBomsAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListProductBoms");
        g.MapPost("/boms", async (HttpContext http, VerpWave2InventoryService h, CreateBomRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateBomAsync(b.BomCode, b.ParentItemCode, b.BaseOutputQty, b.Lines, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateProductBom").RequireIdempotency("inv.bom.create").WithEntityVersion();
        g.MapGet("/boms/explode", async (VerpWave2InventoryService h, string rootItemCode, string targetQty, CancellationToken ct) =>
            TypedResults.Ok(await h.ExplodeBomAsync(rootItemCode, targetQty, ct).ConfigureAwait(false))).WithName("ExplodeProductBom");

        g.MapGet("/requirements", async (VerpWave2InventoryService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListStockRequirementsAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListStockRequirements");
        g.MapPost("/requirements", async (HttpContext http, VerpWave2InventoryService h, CreateStockReqRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateStockRequirementAsync(b.ReqNo, b.ReqKind, b.WarehouseCode, b.ItemCode, b.RequestedQty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateStockRequirement").RequireIdempotency("inv.stock_req.create").WithEntityVersion();
        g.MapPost("/requirements/{id:guid}/approve", async (HttpContext http, VerpWave2InventoryService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveStockRequirementAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveStockRequirement").RequireIdempotency("inv.stock_req.approve").WithEntityVersion(true);
        g.MapPost("/requirements/{id:guid}/fulfill", async (HttpContext http, VerpWave2InventoryService h, Guid id, FulfillStockReqRequest b, CancellationToken ct) =>
        {
            var r = await h.FulfillStockRequirementAsync(id, http.Request.RequireIfMatch(), b.AddQty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("FulfillStockRequirement").RequireIdempotency("inv.stock_req.fulfill").WithEntityVersion(true);

        g.MapGet("/layout", async (VerpWave2InventoryService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListZoneBinsAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListWarehouseZoneBins");
        g.MapPost("/layout", async (HttpContext http, VerpWave2InventoryService h, CreateZoneBinRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateZoneBinAsync(b.WarehouseCode, b.ZoneCode, b.AisleCode, b.RackCode, b.BinCode, b.MaxCapacityQty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateWarehouseZoneBin").RequireIdempotency("wms.layout.create").WithEntityVersion();

        g.MapGet("/stock-takes", async (VerpWave2InventoryService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListStockTakesAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListStockTakePeriods");
        g.MapPost("/stock-takes", async (HttpContext http, VerpWave2InventoryService h, CreateStockTakeRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateStockTakeAsync(b.TakeNo, b.PeriodYm, b.WarehouseCode, b.ZoneCode, b.ItemCode, b.BookQty, b.CountedQty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateStockTakePeriod").RequireIdempotency("inv.stock_take.create").WithEntityVersion();
        g.MapPost("/stock-takes/{id:guid}/confirm", async (HttpContext http, VerpWave2InventoryService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ConfirmStockTakeAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ConfirmStockTakePeriod").RequireIdempotency("inv.stock_take.confirm").WithEntityVersion(true);

        return company;
    }
}
