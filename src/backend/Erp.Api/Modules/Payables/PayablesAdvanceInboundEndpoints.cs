using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Payables.Application;

namespace Erp.Api.Modules.Payables;

[Capability("AP-09")]
[Capability("AP-10")]
internal static class PayablesAdvanceInboundEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/advances", async (ApAdvanceService h, Guid? empId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAdvancesAsync(empId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListEmployeeAdvances");
        g.MapPost("/advances", async (HttpContext http, ApAdvanceService h, CreateAdvanceRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAdvanceAsync(b.LedgerId, b.EmployeeUserId, b.AdvanceDate, b.DueDate, b.CurrencyCode, b.Amount, b.Purpose, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateEmployeeAdvance").RequireIdempotency("ap.advance.create").WithEntityVersion();
        g.MapPost("/advances/{id:guid}/approve", async (HttpContext http, ApAdvanceService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAdvanceAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveEmployeeAdvance").RequireIdempotency("ap.advance.approve").WithEntityVersion(true);

        g.MapGet("/inbound-invoices", async (ApInboundInvoiceService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListInboundInvoices");
        g.MapPost("/inbound-invoices/verify", async (HttpContext http, ApInboundInvoiceService h, VerifyInboundRequest b, CancellationToken ct) =>
        {
            var r = await h.VerifyAsync(b.SellerTaxId, b.InvoiceSeries, b.InvoiceNumber, b.InvoiceDate, b.TotalGross, b.VatAmount, b.PaymentMethod, b.SellerMstStatus, b.RuleVersion, b.SourcePortal, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("VerifyInboundInvoice").RequireIdempotency("ap.inbound.verify").WithEntityVersion();
    }
}
