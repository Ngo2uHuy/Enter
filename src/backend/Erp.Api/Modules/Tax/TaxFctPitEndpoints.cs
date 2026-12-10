using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Tax.Application;

namespace Erp.Api.Modules.Tax;

[Capability("TAX-09")]
[Capability("TAX-10")]
[Capability("TAX-11")]
internal static class TaxFctPitEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/cit", async (TaxReturnAndRegisterService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListCitAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCitWorkingPapers");
        g.MapPost("/cit", async (HttpContext http, TaxReturnAndRegisterService h, PrepareCitRequest b, CancellationToken ct) =>
        {
            var r = await h.PrepareCitAsync(b.FiscalYear, b.PeriodKind, b.AccountingProfit, b.NondeductibleExpenses, b.NondeductibleReasonCode, b.CitRate, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("PrepareCitWorkingPaper").RequireIdempotency("tax.cit.prepare").WithEntityVersion();
        g.MapPost("/cit/{id:guid}/approve", async (HttpContext http, TaxReturnAndRegisterService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveCitAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveCitWorkingPaper").RequireIdempotency("tax.cit.approve").WithEntityVersion(true);

        g.MapGet("/fct", async (TaxFctAndPitService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListFctAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListFctRecords");
        g.MapPost("/fct", async (HttpContext http, TaxFctAndPitService h, CalculateFctRequest b, CancellationToken ct) =>
        {
            var r = await h.CalculateFctAsync(b.ContractorName, b.ContractMode, b.ContractAmount, b.VatRate, b.CitRate, b.CurrencyCode, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CalculateFct").RequireIdempotency("tax.fct.calculate").WithEntityVersion();
        g.MapPost("/fct/{id:guid}/approve", async (HttpContext http, TaxFctAndPitService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveFctAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveFct").RequireIdempotency("tax.fct.approve").WithEntityVersion(true);

        g.MapGet("/pit-certificates", async (TaxFctAndPitService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPitCertificatesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPitCertificates");
        g.MapPost("/pit-certificates", async (HttpContext http, TaxFctAndPitService h, IssuePitCertificateRequest b, CancellationToken ct) =>
        {
            var r = await h.IssuePitCertificateAsync(b.RecipientName, b.RecipientTaxId, b.TaxPeriodKey, b.TaxableIncome, b.PitWithheld, b.PolicyVersion, ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("IssuePitCertificate").RequireIdempotency("tax.pit_cert.issue");
    }
}