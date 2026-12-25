using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Sales.Application;
using Erp.Core.Modules.Sales.Contracts;

namespace Erp.Api.Modules.Sales;

public sealed record CreatePriceListRequest(string Code, string Name, Guid ItemId, string UnitPrice, string MaxDiscountPct, string CurrencyCode, DateOnly EffectiveFrom, DateOnly? EffectiveTo);
public sealed record CreateQuoteRequest(string QuoteNo, Guid CustomerPartyId, Guid ItemId, string Quantity, string UnitPrice, string DiscountPct, string MaxDiscountPct, string TaxRate, string CurrencyCode, DateOnly ValidUntil);
public sealed record CreateSoRequest(string OrderNo, Guid CustomerPartyId, Guid? ItemId = null, string Quantity = "0", string UnitPrice = "0", string DiscountPct = "0", string MaxDiscountPct = "0", string TaxRate = "0", string CurrencyCode = "VND", DateOnly? OrderDate = null, bool IsConsignment = false, IReadOnlyList<SalesOrderLineInput>? Lines = null, bool Submit = true);
public sealed record AmendSoRequest(string Quantity = "0", string UnitPrice = "0", string DiscountPct = "0", IReadOnlyList<SalesOrderLineInput>? Lines = null);
public sealed record EditSoLinesRequest(IReadOnlyList<SalesOrderLineInput> Lines);
public sealed record CheckCreditRequest(Guid SalesOrderId, string CreditLimit, string CurrentExposure, bool HasOverdue);
public sealed record OverrideCreditRequest(string Reason, int ValidHours);
public sealed record PostDeliveryRequest(string DeliveryNo, Guid SalesOrderId, Guid WarehouseId, string Quantity, DateOnly DeliveryDate, bool ControlTransferred, Guid? SalesOrderLineId = null);
public sealed record CreateInvoiceReqRequest(string RequestRef, Guid SalesOrderId, Guid? DeliveryId, string BillableQty, Guid? SalesOrderLineId = null);
public sealed record CreateSalReturnRequest(string ReturnNo, Guid DeliveryId, string Quantity, string Reason);

[Capability("SAL-01")]
[Capability("SAL-02")]
[Capability("SAL-03")]
public static class SalesEndpoints
{
    public static RouteGroupBuilder MapCompanySales(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/sales").WithTags("Sales");
        g.MapGet("/price-lists", async (SalesPriceListService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPriceLists");
        g.MapPost("/price-lists", async (HttpContext http, SalesPriceListService h, CreatePriceListRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.Code, b.Name, b.ItemId, b.UnitPrice, b.MaxDiscountPct, b.CurrencyCode, b.EffectiveFrom, b.EffectiveTo, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreatePriceList").RequireIdempotency("sal.pl.create").WithEntityVersion();
        g.MapPost("/price-lists/{id:guid}/approve", async (HttpContext http, SalesPriceListService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApprovePriceList").RequireIdempotency("sal.pl.approve").WithEntityVersion(true);

        g.MapGet("/quotes", async (SalesQuoteService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListSalesQuotes");
        g.MapPost("/quotes", async (HttpContext http, SalesQuoteService h, CreateQuoteRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.QuoteNo, b.CustomerPartyId, b.ItemId, b.Quantity, b.UnitPrice, b.DiscountPct, b.MaxDiscountPct, b.TaxRate, b.CurrencyCode, b.ValidUntil, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateSalesQuote").RequireIdempotency("sal.qt.create").WithEntityVersion();
        g.MapPost("/quotes/{id:guid}/approve", async (HttpContext http, SalesQuoteService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveSalesQuote").RequireIdempotency("sal.qt.approve").WithEntityVersion(true);

        g.MapGet("/orders", async (SalesOrderService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListSalesOrders");
        g.MapPost("/orders", async (HttpContext http, SalesOrderService h, CreateSoRequest b, CancellationToken ct) =>
        {
            var orderDate = b.OrderDate ?? default;
            var lines = b.Lines ?? [new SalesOrderLineInput(b.ItemId ?? Guid.Empty, null, b.Quantity, b.UnitPrice, b.DiscountPct, b.TaxRate, orderDate)];
            var r = await h.CreateAsync(b.OrderNo, b.CustomerPartyId, b.CurrencyCode, orderDate, b.IsConsignment, lines, b.Submit, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateSalesOrder").RequireIdempotency("sal.so.create").WithEntityVersion();
        g.MapPost("/orders/{id:guid}/approve", async (HttpContext http, SalesOrderService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveSalesOrder").RequireIdempotency("sal.so.approve").WithEntityVersion(true);
        g.MapPost("/orders/{id:guid}/amend", async (HttpContext http, SalesOrderService h, Guid id, AmendSoRequest b, CancellationToken ct) =>
        {
            var r = b.Lines is null
                ? await h.AmendAsync(id, http.Request.RequireIfMatch(), b.Quantity, b.UnitPrice, b.DiscountPct, ct).ConfigureAwait(false)
                : await h.AmendAsync(id, http.Request.RequireIfMatch(), b.Lines, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("AmendSalesOrder").RequireIdempotency("sal.so.amend").WithEntityVersion(true);

        g.MapGet("/orders/{id:guid}", async (HttpContext http, SalesOrderService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.GetAsync(id, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("GetSalesOrder");
        g.MapPut("/orders/{id:guid}/lines", async (HttpContext http, SalesOrderService h, Guid id, EditSoLinesRequest b, CancellationToken ct) =>
        {
            var r = await h.EditDraftAsync(id, http.Request.RequireIfMatch(), b.Lines, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("EditSalesOrderLines").RequireIdempotency("sal.so.edit").WithEntityVersion(true);
        g.MapPost("/orders/{id:guid}/submit", async (HttpContext http, SalesOrderService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.SubmitAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("SubmitSalesOrder").RequireIdempotency("sal.so.submit").WithEntityVersion(true);

        SalesFulfillmentEndpoints.Map(g);
        return company;
    }
}
