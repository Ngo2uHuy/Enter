using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Purchasing.Application;

namespace Erp.Api.Modules.Purchasing;

public sealed record PostServiceAcceptanceRequest(string AcceptanceNo, Guid PoId, Guid SiteWarehouseId, string Quantity, DateOnly AcceptanceDate, Guid? PoLineId = null);

[Capability("PUR-04")]
[Capability("PUR-05")]
[Capability("PUR-06")]
internal static class PurchasingOpsEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/orders/{id:guid}/receipt-document-options", async (GoodsReceiptService h, Guid id, CancellationToken ct) =>
            TypedResults.Ok(await h.DocumentOptionsAsync(id, ct).ConfigureAwait(false))).WithName("GetReceiptDocumentOptions");
        g.MapGet("/receipt-documents", async (GoodsReceiptService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListDocumentsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListReceiptDocuments");
        g.MapGet("/receipt-documents/{id:guid}", async (HttpContext http, GoodsReceiptService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.GetDocumentAsync(id, ct).ConfigureAwait(false); http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("GetReceiptDocument");
        g.MapPost("/receipt-documents/preview", async (GoodsReceiptService h, PreviewReceiptDocumentRequest b, CancellationToken ct) =>
            TypedResults.Ok(await h.PreviewDocumentAsync(b.PoId, b.WarehouseId, b.ReceiptDate, b.PoVersion, b.Lines, ct).ConfigureAwait(false))).WithName("PreviewReceiptDocument");
        g.MapPost("/receipt-documents", async (HttpContext http, GoodsReceiptService h, PostReceiptDocumentRequest b, CancellationToken ct) =>
        {
            var r = await h.PostDocumentAsync(b.ReceiptNo, b.PoId, b.WarehouseId, b.ReceiptDate, b.ExpectedPoVersion, b.Lines, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("PostReceiptDocument").RequireIdempotency("pur.gr.document.post").WithEntityVersion();
        g.MapGet("/orders/receivable", async (GoodsReceiptService h, string? search, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListReceivableAsync(search, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListReceivablePurchaseOrders");
        g.MapGet("/orders/{id:guid}/receipt-options", async (GoodsReceiptService h, Guid id, Guid? poLineId, CancellationToken ct) =>
            TypedResults.Ok(await h.OptionsAsync(id, ct, poLineId).ConfigureAwait(false))).WithName("GetReceiptOptions");
        g.MapPost("/receipts/preview", async (GoodsReceiptService h, PreviewGoodsReceiptRequest b, CancellationToken ct) =>
            TypedResults.Ok(await h.PreviewAsync(b.PoId, b.UomId, b.Quantity, b.ReceiptDate, b.PoVersion, ct, b.PoLineId).ConfigureAwait(false))).WithName("PreviewGoodsReceipt");
        g.MapGet("/receipts", async (GoodsReceiptService h, int? limit, bool? standalone, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct, standalone ?? false).ConfigureAwait(false) })).WithName("ListGoodsReceipts");
        g.MapPost("/receipts", async (HttpContext http, GoodsReceiptService h, PostGoodsReceiptRequest b, CancellationToken ct) =>
        {
            var r = await h.PostAsync(b.ReceiptNo, b.PoId, b.WarehouseId, b.Quantity, b.ReceiptDate, ct,
                b.UomId, b.ExpectedPoVersion, b.ExpectedUomPolicy, b.PoLineId).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("PostGoodsReceipt").RequireIdempotency("pur.gr.post").WithEntityVersion();
        g.MapPost("/service-acceptances", async (HttpContext http, ServiceAcceptanceService h, PostServiceAcceptanceRequest b, CancellationToken ct) =>
        {
            var r = await h.AcceptAsync(b.AcceptanceNo, b.PoId, b.SiteWarehouseId, b.Quantity, b.AcceptanceDate, ct, b.PoLineId).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("PostServiceAcceptance").RequireIdempotency("pur.service.accept").WithEntityVersion();

        g.MapGet("/matches", async (PurchaseInvoiceMatchService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListInvoiceMatches");
        g.MapPost("/matches", async (HttpContext http, PurchaseInvoiceMatchService h, MatchInvoiceRequest b, CancellationToken ct) =>
        {
            var r = await h.MatchAsync(b.PoId, b.ReceiptId, b.SupplierInvoiceId, b.MatchMode, b.InvoiceQty, b.InvoiceAmount, ct, b.PoLineId, b.InvoiceLineId).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("MatchSupplierInvoice").RequireIdempotency("pur.match.create").WithEntityVersion();
        g.MapPost("/matches/{id:guid}/approve-exception", async (HttpContext http, PurchaseInvoiceMatchService h, Guid id, ApproveMatchExceptionRequest b, CancellationToken ct) =>
        {
            var r = await h.ApproveExceptionAsync(id, http.Request.RequireIfMatch(), b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveMatchException").RequireIdempotency("pur.match.override").WithEntityVersion(true);

        g.MapGet("/returns", async (PurchaseReturnService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPurchaseReturns");
        g.MapPost("/returns", async (HttpContext http, PurchaseReturnService h, CreatePurReturnRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.ReturnNo, b.ReceiptId, b.Quantity, b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreatePurchaseReturn").RequireIdempotency("pur.ret.create").WithEntityVersion();
        g.MapPost("/returns/{id:guid}/approve", async (HttpContext http, PurchaseReturnService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAndPostAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApprovePurchaseReturn").RequireIdempotency("pur.ret.approve").WithEntityVersion(true);
    }
}
