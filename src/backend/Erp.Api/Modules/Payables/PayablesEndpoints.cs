using Erp.Api.Http;
using Erp.Api.Platform;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Payables.Application;

namespace Erp.Api.Modules.Payables;

public sealed record CreateApInvoiceRequest(Guid LedgerId, Guid PartyId, string SupplierInvoiceNo, DateOnly InvoiceDate, DateOnly DueDate, string CurrencyCode, string ExchangeRate, string SubtotalAmount, string TaxAmount, string MatchStatus,
    IReadOnlyList<Erp.Core.Modules.Payables.Contracts.SupplierInvoiceLineInput>? Lines = null);
public sealed record CreatePrepaymentRequest(Guid LedgerId, Guid PartyId, DateOnly PrepaymentDate, string CurrencyCode, string Amount);
public sealed record ApplyPrepaymentRequest(Guid InvoiceId, string Amount);
public sealed record CreateAdvanceRequest(Guid LedgerId, Guid EmployeeUserId, DateOnly AdvanceDate, DateOnly DueDate, string CurrencyCode, string Amount, string Purpose);
public sealed record VerifyInboundRequest(string SellerTaxId, string InvoiceSeries, string InvoiceNumber, DateOnly InvoiceDate, string TotalGross, string VatAmount, string PaymentMethod, string SellerMstStatus, string RuleVersion, string SourcePortal);

[Capability("AP-01")]
[Capability("AP-02")]
[Capability("AP-03")]
[Capability("AP-04")]
[Capability("AP-05")]
public static class PayablesEndpoints
{
    public static RouteGroupBuilder MapCompanyPayables(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/payables").WithTags("Payables");
        g.MapGet("/invoices", async (ApInvoiceService h, Guid? partyId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListInvoicesAsync(partyId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListApInvoices");
        g.MapGet("/invoices/{id:guid}", async (HttpContext http, ApInvoiceService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.GetInvoiceAsync(id, ct).ConfigureAwait(false); http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("GetApInvoice");
        g.MapPost("/invoices", async (HttpContext http, ApInvoiceService h, CreateApInvoiceRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateInvoiceAsync(b.LedgerId, b.PartyId, b.SupplierInvoiceNo, b.InvoiceDate, b.DueDate, b.CurrencyCode, b.ExchangeRate, b.SubtotalAmount, b.TaxAmount, b.MatchStatus, ct, b.Lines).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateApInvoice").RequireIdempotency("ap.invoice.create").WithEntityVersion();
        g.MapPost("/invoices/{id:guid}/submit", async (HttpContext http, ApInvoiceService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.SubmitInvoiceAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("SubmitApInvoice").RequireIdempotency("ap.invoice.submit").WithEntityVersion(true);
        g.MapPost("/invoices/{id:guid}/approve", async (HttpContext http, ApInvoiceService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveInvoiceAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveApInvoice").RequireIdempotency("ap.invoice.approve").WithEntityVersion(true);
        g.MapPost("/invoices/{id:guid}/post", async (HttpContext http, ApInvoiceService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.PostInvoiceAsync(id, http.Request.RequireIfMatch(), null, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("PostApInvoice").RequireIdempotency("ap.invoice.post").WithEntityVersion(true);
        g.MapPost("/invoices/{id:guid}/cancel", async (HttpContext http, ApInvoiceService h, Guid id, IamReasonRequest b, CancellationToken ct) =>
        {
            var r = await h.CancelInvoiceAsync(id, http.Request.RequireIfMatch(), b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("CancelApInvoice").RequireIdempotency("ap.invoice.cancel").WithEntityVersion(true);
        g.MapPost("/invoices/{id:guid}/hold", async (HttpContext http, ApInvoiceService h, Guid id, IamReasonRequest b, CancellationToken ct) =>
        {
            var r = await h.SetHoldAsync(id, http.Request.RequireIfMatch(), true, b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("HoldApInvoice").RequireIdempotency("ap.hold.apply").WithEntityVersion(true);
        g.MapPost("/invoices/{id:guid}/release-hold", async (HttpContext http, ApInvoiceService h, Guid id, IamReasonRequest b, CancellationToken ct) =>
        {
            var r = await h.SetHoldAsync(id, http.Request.RequireIfMatch(), false, b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ReleaseApHold").RequireIdempotency("ap.hold.release").WithEntityVersion(true);
        g.MapGet("/prepayments", async (ApInvoiceService h, Guid? partyId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPrepaymentsAsync(partyId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListApPrepayments");
        g.MapPost("/prepayments", async (HttpContext http, ApInvoiceService h, CreatePrepaymentRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePrepaymentAsync(b.LedgerId, b.PartyId, b.PrepaymentDate, b.CurrencyCode, b.Amount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateApPrepayment").RequireIdempotency("ap.prepayment.create").WithEntityVersion();
        g.MapPost("/prepayments/{id:guid}/apply", async (HttpContext http, ApInvoiceService h, Guid id, ApplyPrepaymentRequest b, CancellationToken ct) =>
        {
            var r = await h.ApplyPrepaymentAsync(id, http.Request.RequireIfMatch(), b.InvoiceId, b.Amount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApplyApPrepayment").RequireIdempotency("ap.prepayment.apply").WithEntityVersion(true);
        g.MapGet("/notes", async (ApInvoiceService h, Guid? invoiceId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListNotesAsync(invoiceId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListApNotes");
        PayablesAdvanceInboundEndpoints.Map(g);
        return company;
    }
}
