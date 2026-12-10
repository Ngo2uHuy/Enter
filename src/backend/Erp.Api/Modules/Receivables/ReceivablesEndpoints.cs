using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Receivables.Application;

namespace Erp.Api.Modules.Receivables;

public sealed record CreateArInvoiceRequest(Guid LedgerId, Guid PartyId, DateOnly InvoiceDate, DateOnly DueDate, string CurrencyCode, string ExchangeRate, string SubtotalAmount, string TaxAmount);
public sealed record CreateArReceiptRequest(Guid LedgerId, Guid PartyId, DateOnly ReceiptDate, string CurrencyCode, string ExchangeRate, string Amount, string PaymentDiscount);
public sealed record AllocateArReceiptRequest(Guid InvoiceId, DateOnly AllocationDate, string Amount, string DiscountAmount);
public sealed record CreateArNoteRequest(Guid OriginalInvoiceId, string NoteKind, DateOnly NoteDate, string Amount, string TaxAmount, string Reason);

[Capability("AR-01")]
[Capability("AR-02")]
[Capability("AR-03")]
[Capability("AR-04")]
public static class ReceivablesEndpoints
{
    public static RouteGroupBuilder MapCompanyReceivables(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/receivables").WithTags("Receivables");
        g.MapGet("/invoices", async (ArService h, Guid? partyId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListInvoicesAsync(partyId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListArInvoices");
        g.MapPost("/invoices", async (HttpContext http, ArService h, CreateArInvoiceRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateInvoiceAsync(b.LedgerId, b.PartyId, b.InvoiceDate, b.DueDate, b.CurrencyCode, b.ExchangeRate, b.SubtotalAmount, b.TaxAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateArInvoice").RequireIdempotency("ar.invoice.create").WithEntityVersion();
        g.MapPost("/invoices/{id:guid}/post", async (HttpContext http, ArService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.PostInvoiceAsync(id, http.Request.RequireIfMatch(), null, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("PostArInvoice").RequireIdempotency("ar.invoice.post").WithEntityVersion(true);

        g.MapGet("/receipts", async (ArService h, Guid? partyId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListReceiptsAsync(partyId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListArReceipts");
        g.MapPost("/receipts", async (HttpContext http, ArService h, CreateArReceiptRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateReceiptAsync(b.LedgerId, b.PartyId, b.ReceiptDate, b.CurrencyCode, b.ExchangeRate, b.Amount, b.PaymentDiscount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateArReceipt").RequireIdempotency("ar.receipt.create").WithEntityVersion();
        g.MapPost("/receipts/{receiptId:guid}/allocate", async (HttpContext http, ArService h, Guid receiptId, AllocateArReceiptRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.AllocateReceiptAsync(receiptId, b.InvoiceId, b.AllocationDate, b.Amount, b.DiscountAmount, ct).ConfigureAwait(false)))
            .WithName("AllocateArReceipt").RequireIdempotency("ar.receipt.allocate");

        g.MapGet("/notes", async (ArNotesAndAgingService h, Guid? invoiceId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListNotesAsync(invoiceId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListArNotes");
        g.MapPost("/notes", async (HttpContext http, ArNotesAndAgingService h, CreateArNoteRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateNoteAsync(b.OriginalInvoiceId, b.NoteKind, b.NoteDate, b.Amount, b.TaxAmount, b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateArNote").RequireIdempotency("ar.note.create").WithEntityVersion();
        g.MapGet("/aging", async (ArNotesAndAgingService h, Guid partyId, DateOnly asOf, CancellationToken ct) =>
            TypedResults.Ok(await h.GetAgingAsOfAsync(partyId, asOf, ct).ConfigureAwait(false))).WithName("GetArAging");
        return company;
    }
}
