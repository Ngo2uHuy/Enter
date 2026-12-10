using Erp.Api.Http;
using Erp.Api.Security;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Tax.Application;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Modules.Tax;

public sealed record CreateEinvoiceSeriesRequest(string ProviderCode, string FormCode, string SeriesCode, bool HasTaxAuthorityCode, bool IsPosCashRegister, string XmlSchemaVersion, DateOnly EffectiveFrom);
public sealed record IssueEinvoiceRequest(Guid SeriesId, Guid SourceInvoiceId, string InternalRequestRef, string PaymentMethod, bool IsRegisteredAsset, string TotalAmount, string VatAmount);
public sealed record ReconcileEinvoiceRequest(string Status, string? ProviderInvoiceNo, string? TaxAuthorityCode);
public sealed record CreateEinvoiceCorrectionRequest(Guid OriginalDocumentId, string CorrectionMethod, string Reason, string DeltaAmount);

[Capability("TAX-03")]
[Capability("TAX-04")]
[Capability("TAX-12")]
internal static class TaxComplianceEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/einvoice-series", async (TaxEinvoiceSeriesService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListSeriesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListEinvoiceSeries");
        g.MapPost("/einvoice-series", async (HttpContext http, TaxEinvoiceSeriesService h, CreateEinvoiceSeriesRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateSeriesAsync(b.ProviderCode, b.FormCode, b.SeriesCode, b.HasTaxAuthorityCode, b.IsPosCashRegister, b.XmlSchemaVersion, b.EffectiveFrom, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateEinvoiceSeries").RequireIdempotency("tax.einvoice_series.create").WithEntityVersion();
        g.MapPost("/einvoice-series/{id:guid}/approve", async (HttpContext http, TaxEinvoiceSeriesService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveSeriesAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveEinvoiceSeries").RequireIdempotency("tax.einvoice_series.approve").WithEntityVersion(true);

        g.MapGet("/einvoices", async (TaxEinvoiceIssueService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListEinvoices");
        g.MapPost("/einvoices", async (HttpContext http, TaxEinvoiceIssueService h, IssueEinvoiceRequest b, CancellationToken ct) =>
        {
            var sid = http.User.ToAuthenticatedPrincipal().SessionId ?? throw SessionErrors.Required();
            var r = await h.IssueAsync(b.SeriesId, b.SourceInvoiceId, b.InternalRequestRef, b.PaymentMethod, b.IsRegisteredAsset, b.TotalAmount, b.VatAmount, sid, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("IssueEinvoice").RequireIdempotency("tax.einvoice.issue").WithEntityVersion();
        g.MapPost("/einvoices/{id:guid}/reconcile", async (HttpContext http, TaxEinvoiceIssueService h, Guid id, ReconcileEinvoiceRequest b, CancellationToken ct) =>
        {
            var r = await h.ReconcileProviderStatusAsync(id, http.Request.RequireIfMatch(), b.Status, b.ProviderInvoiceNo, b.TaxAuthorityCode, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ReconcileEinvoice").RequireIdempotency("tax.einvoice.reconcile").WithEntityVersion(true);

        g.MapGet("/einvoice-corrections", async (TaxEinvoiceCorrectionService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListEinvoiceCorrections");
        g.MapPost("/einvoice-corrections", async (HttpContext http, TaxEinvoiceCorrectionService h, CreateEinvoiceCorrectionRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.OriginalDocumentId, b.CorrectionMethod, b.Reason, b.DeltaAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateEinvoiceCorrection").RequireIdempotency("tax.einvoice_correction.create").WithEntityVersion();
        g.MapPost("/einvoice-corrections/{id:guid}/approve", async (HttpContext http, TaxEinvoiceCorrectionService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveEinvoiceCorrection").RequireIdempotency("tax.einvoice_correction.approve").WithEntityVersion(true);
    }
}