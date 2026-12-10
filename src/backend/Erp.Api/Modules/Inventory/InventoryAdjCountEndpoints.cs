using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Inventory.Application;

namespace Erp.Api.Modules.Inventory;

[Capability("INV-04")]
[Capability("INV-05")]
internal static class InventoryAdjCountEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/adjustments", async (InventoryAdjustmentService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListStockAdjustments");
        g.MapPost("/adjustments", async (HttpContext http, InventoryAdjustmentService h, CreateAdjustmentRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.WarehouseId, b.ItemId, b.AdjustmentDate, b.QuantityDelta, b.UnitCost, b.ReasonCode, b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateStockAdjustment").RequireIdempotency("inv.adjustment.create").WithEntityVersion();
        g.MapPost("/adjustments/{id:guid}/approve", async (HttpContext http, InventoryAdjustmentService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveStockAdjustment").RequireIdempotency("inv.adjustment.approve").WithEntityVersion(true);
        g.MapPost("/adjustments/{id:guid}/post", async (HttpContext http, InventoryAdjustmentService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.PostAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("PostStockAdjustment").RequireIdempotency("inv.adjustment.post").WithEntityVersion(true);

        g.MapGet("/counts", async (InventoryCountService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPhysicalCounts");
        g.MapPost("/counts", async (HttpContext http, InventoryCountService h, FreezeCountRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAndFreezeAsync(b.WarehouseId, b.ItemId, b.CountDate, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("FreezePhysicalCount").RequireIdempotency("inv.count.freeze").WithEntityVersion();
        g.MapPost("/counts/{id:guid}/record", async (HttpContext http, InventoryCountService h, Guid id, RecordCountRequest b, CancellationToken ct) =>
        {
            var r = await h.RecordAsync(id, http.Request.RequireIfMatch(), b.CountedQty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("RecordPhysicalCount").RequireIdempotency("inv.count.record").WithEntityVersion(true);
        g.MapPost("/counts/{id:guid}/approve", async (HttpContext http, InventoryCountService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveVarianceAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApprovePhysicalCount").RequireIdempotency("inv.count.approve").WithEntityVersion(true);
        g.MapPost("/counts/{id:guid}/post", async (HttpContext http, InventoryCountService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.PostVarianceAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("PostPhysicalCount").RequireIdempotency("inv.count.post").WithEntityVersion(true);
    }
}
