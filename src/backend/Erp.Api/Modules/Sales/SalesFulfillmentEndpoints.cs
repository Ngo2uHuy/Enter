using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Sales.Application;

namespace Erp.Api.Modules.Sales;

[Capability("SAL-04")]
[Capability("SAL-05")]
[Capability("SAL-06")]
[Capability("SAL-07")]
internal static class SalesFulfillmentEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/credit-checks", async (SalesCreditService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCreditChecks");
        g.MapPost("/credit-checks", async (HttpContext http, SalesCreditService h, CheckCreditRequest b, CancellationToken ct) =>
        {
            var r = await h.CheckAsync(b.SalesOrderId, b.CreditLimit, b.CurrentExposure, b.HasOverdue, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("EvaluateCreditCheck").RequireIdempotency("sal.cc.check").WithEntityVersion();
        g.MapPost("/credit-checks/{id:guid}/override", async (HttpContext http, SalesCreditService h, Guid id, OverrideCreditRequest b, CancellationToken ct) =>
        {
            var r = await h.OverrideHoldAsync(id, http.Request.RequireIfMatch(), b.Reason, b.ValidHours, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("OverrideCreditHold").RequireIdempotency("sal.cc.override").WithEntityVersion(true);

        g.MapGet("/deliveries", async (SalesDeliveryService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListSalesDeliveries");
        g.MapPost("/deliveries", async (HttpContext http, SalesDeliveryService h, PostDeliveryRequest b, CancellationToken ct) =>
        {
            var r = await h.PostAsync(b.DeliveryNo, b.SalesOrderId, b.WarehouseId, b.Quantity, b.DeliveryDate, b.ControlTransferred, b.SalesOrderLineId, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("PostSalesDelivery").RequireIdempotency("sal.del.post").WithEntityVersion();

        g.MapGet("/invoice-requests", async (SalesInvoiceRequestService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListInvoiceRequests");
        g.MapPost("/invoice-requests", async (HttpContext http, SalesInvoiceRequestService h, CreateInvoiceReqRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.RequestRef, b.SalesOrderId, b.DeliveryId, b.BillableQty, b.SalesOrderLineId, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateInvoiceRequest").RequireIdempotency("sal.ireq.create").WithEntityVersion();

        g.MapGet("/returns", async (SalesReturnService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListSalesReturns");
        g.MapPost("/returns", async (HttpContext http, SalesReturnService h, CreateSalReturnRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.ReturnNo, b.DeliveryId, b.Quantity, b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateSalesReturn").RequireIdempotency("sal.ret.create").WithEntityVersion();
        g.MapPost("/returns/{id:guid}/approve", async (HttpContext http, SalesReturnService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAndPostAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveSalesReturn").RequireIdempotency("sal.ret.approve").WithEntityVersion(true);
    }
}
