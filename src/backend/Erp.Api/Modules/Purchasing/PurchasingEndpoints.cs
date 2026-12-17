using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Purchasing.Application;

namespace Erp.Api.Modules.Purchasing;

public sealed record CreateRequisitionRequest(string RequisitionNo, string CostCenterCode, Guid ItemId, string Quantity, string EstimatedAmount, string CurrencyCode, string Reason);
public sealed record CreatePoRequest(string PoNo, Guid SupplierPartyId, Guid ItemId, string Quantity, string UnitPrice, string TolerancePct, string CurrencyCode, DateOnly OrderDate,
    IReadOnlyList<Erp.Core.Modules.Purchasing.Contracts.PurchaseOrderLineInput>? Lines = null);
public sealed record AmendPoRequest(string Quantity, string UnitPrice);
public sealed record AmendPoLinesRequest(IReadOnlyList<Erp.Core.Modules.Purchasing.Contracts.PurchaseOrderLineInput> Lines);
public sealed record PostGoodsReceiptRequest(string ReceiptNo, Guid PoId, Guid WarehouseId, string Quantity, DateOnly ReceiptDate,
    Guid? UomId = null, long? ExpectedPoVersion = null, string? ExpectedUomPolicy = null, Guid? PoLineId = null);
public sealed record PreviewGoodsReceiptRequest(Guid PoId, Guid UomId, string Quantity, DateOnly ReceiptDate, long PoVersion, Guid? PoLineId = null);
public sealed record PreviewReceiptDocumentRequest(Guid PoId, Guid WarehouseId, DateOnly ReceiptDate, long PoVersion,
    IReadOnlyList<Erp.Core.Modules.Purchasing.Contracts.ReceiptDocumentLineInput> Lines);
public sealed record PostReceiptDocumentRequest(string ReceiptNo, Guid PoId, Guid WarehouseId, DateOnly ReceiptDate, long ExpectedPoVersion,
    IReadOnlyList<Erp.Core.Modules.Purchasing.Contracts.ReceiptDocumentLineInput> Lines);
public sealed record MatchInvoiceRequest(Guid PoId, Guid? ReceiptId, Guid SupplierInvoiceId, string MatchMode, string InvoiceQty, string InvoiceAmount, Guid? PoLineId = null, Guid? InvoiceLineId = null);
public sealed record ApproveMatchExceptionRequest(string Reason);
public sealed record CreatePurReturnRequest(string ReturnNo, Guid ReceiptId, string Quantity, string Reason);

[Capability("PUR-01")]
[Capability("PUR-03")]
public static class PurchasingEndpoints
{
    public static RouteGroupBuilder MapCompanyPurchasing(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/purchasing").WithTags("Purchasing");
        g.MapGet("/requisitions", async (PurchaseRequisitionService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListRequisitions");
        g.MapPost("/requisitions", async (HttpContext http, PurchaseRequisitionService h, CreateRequisitionRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.RequisitionNo, b.CostCenterCode, b.ItemId, b.Quantity, b.EstimatedAmount, b.CurrencyCode, b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateRequisition").RequireIdempotency("pur.req.create").WithEntityVersion();
        g.MapPost("/requisitions/{id:guid}/approve", async (HttpContext http, PurchaseRequisitionService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveRequisition").RequireIdempotency("pur.req.approve").WithEntityVersion(true);

        g.MapGet("/orders", async (PurchaseOrderService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPurchaseOrders");
        g.MapGet("/orders/{id:guid}", async (HttpContext http, PurchaseOrderService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.GetAsync(id, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("GetPurchaseOrder");
        g.MapPost("/orders", async (HttpContext http, PurchaseOrderService h, CreatePoRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.PoNo, b.SupplierPartyId, b.ItemId, b.Quantity, b.UnitPrice, b.TolerancePct, b.CurrencyCode, b.OrderDate, ct, b.Lines).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreatePurchaseOrder").RequireIdempotency("pur.po.create").WithEntityVersion();
        g.MapPost("/orders/{id:guid}/approve", async (HttpContext http, PurchaseOrderService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApprovePurchaseOrder").RequireIdempotency("pur.po.approve").WithEntityVersion(true);
        g.MapPost("/orders/{id:guid}/amend", async (HttpContext http, PurchaseOrderService h, Guid id, AmendPoRequest b, CancellationToken ct) =>
        {
            var r = await h.AmendAsync(id, http.Request.RequireIfMatch(), b.Quantity, b.UnitPrice, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("AmendPurchaseOrder").RequireIdempotency("pur.po.amend").WithEntityVersion(true);
        g.MapPost("/orders/{id:guid}/lines", async (HttpContext http, PurchaseOrderService h, Guid id, AmendPoLinesRequest b, CancellationToken ct) =>
        {
            var r = await h.AmendLinesAsync(id, http.Request.RequireIfMatch(), b.Lines, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("AmendPurchaseOrderLines").RequireIdempotency("pur.po.amend_lines").WithEntityVersion(true);

        PurchasingOpsEndpoints.Map(g);
        return company;
    }
}
