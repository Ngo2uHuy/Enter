using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Inventory.Application;

namespace Erp.Api.Modules.Inventory;

[Capability("INV-03")]
[Capability("INV-13")]
internal static class InventoryOpsEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/transfers", async (InventoryTransferService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListStockTransfers");
        g.MapPost("/transfers", async (HttpContext http, InventoryTransferService h, CreateTransferRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.TransferNo, b.FromWarehouseId, b.ToWarehouseId, b.ItemId, b.Quantity, b.TransferDate, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateStockTransfer").RequireIdempotency("inv.transfer.create").WithEntityVersion();
        g.MapPost("/transfers/{id:guid}/ship", async (HttpContext http, InventoryTransferService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ShipAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ShipStockTransfer").RequireIdempotency("inv.transfer.ship").WithEntityVersion(true);
        g.MapPost("/transfers/{id:guid}/receive", async (HttpContext http, InventoryTransferService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ReceiveAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ReceiveStockTransfer").RequireIdempotency("inv.transfer.receive").WithEntityVersion(true);

        g.MapGet("/transfer-docs", async (InventoryTransferDocService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListTransferDocs");
        g.MapPost("/transfer-docs", async (HttpContext http, InventoryTransferDocService h, IssueTransferDocRequest b, CancellationToken ct) =>
        {
            var r = await h.IssueAsync(b.TransferId, b.SeriesCode, b.RequestRef, b.TransportInfo, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("IssueTransferDoc").RequireIdempotency("inv.transfer_doc.issue").WithEntityVersion();

        InventoryAdjCountEndpoints.Map(g);
    }
}
