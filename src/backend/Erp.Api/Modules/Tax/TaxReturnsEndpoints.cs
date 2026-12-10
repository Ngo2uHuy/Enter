using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Tax.Application;

namespace Erp.Api.Modules.Tax;

public sealed record RecordVatFactRequest(string Direction, string SourceType, Guid SourceId, string TaxCode, DateOnly TaxDate, string TaxPeriodKey, string NetAmount, string TaxAmount, bool Recoverable, string CurrencyCode);
public sealed record PrepareTaxReturnRequest(string ReturnKind, string TaxPeriodKey, string SchemaVersion, string PayableAmount, string PayloadJson);
public sealed record MarkTaxReturnFiledRequest(string FilingConfirmationNo);
public sealed record CalculateWithholdingRequest(string Kind, string PartyRef, DateOnly TaxDate, string GrossAmount, string TaxRate, string CurrencyCode, string RuleVersion);
public sealed record PrepareCitRequest(int FiscalYear, string PeriodKind, string AccountingProfit, string NondeductibleExpenses, string? NondeductibleReasonCode, string CitRate);
public sealed record CalculateFctRequest(string ContractorName, string ContractMode, string ContractAmount, string VatRate, string CitRate, string CurrencyCode);
public sealed record IssuePitCertificateRequest(string RecipientName, string RecipientTaxId, string TaxPeriodKey, string TaxableIncome, string PitWithheld, string PolicyVersion);

[Capability("TAX-02")]
[Capability("TAX-05")]
[Capability("TAX-06")]
internal static class TaxReturnsEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/vat-facts", async (TaxReturnAndRegisterService h, string? periodKey, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListVatFactsAsync(periodKey, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListVatFacts");
        g.MapPost("/vat-facts", async (HttpContext http, TaxReturnAndRegisterService h, RecordVatFactRequest b, CancellationToken ct) =>
        {
            var r = await h.RecordVatFactAsync(b.Direction, b.SourceType, b.SourceId, b.TaxCode, b.TaxDate, b.TaxPeriodKey, b.NetAmount, b.TaxAmount, b.Recoverable, b.CurrencyCode, ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RecordVatFact").RequireIdempotency("tax.vat_fact.record");

        g.MapGet("/returns", async (TaxReturnAndRegisterService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListReturnsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListTaxReturns");
        g.MapPost("/returns", async (HttpContext http, TaxReturnAndRegisterService h, PrepareTaxReturnRequest b, CancellationToken ct) =>
        {
            var r = await h.PrepareReturnAsync(b.ReturnKind, b.TaxPeriodKey, b.SchemaVersion, b.PayableAmount, b.PayloadJson, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("PrepareTaxReturn").RequireIdempotency("tax.return.prepare").WithEntityVersion();
        g.MapPost("/returns/{id:guid}/approve", async (HttpContext http, TaxReturnAndRegisterService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveReturnAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveTaxReturn").RequireIdempotency("tax.return.approve").WithEntityVersion(true);
        g.MapPost("/returns/{id:guid}/export", async (HttpContext http, TaxReturnAndRegisterService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ExportReturnAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ExportTaxReturn").RequireIdempotency("tax.return.export").WithEntityVersion(true);
        g.MapPost("/returns/{id:guid}/mark-filed", async (HttpContext http, TaxReturnAndRegisterService h, Guid id, MarkTaxReturnFiledRequest b, CancellationToken ct) =>
        {
            var r = await h.MarkReturnFiledAsync(id, http.Request.RequireIfMatch(), b.FilingConfirmationNo, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("MarkTaxReturnFiled").RequireIdempotency("tax.return.mark_filed").WithEntityVersion(true);

        g.MapGet("/withholdings", async (TaxReturnAndRegisterService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListWithholdingsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListWithholdings");
        g.MapPost("/withholdings", async (HttpContext http, TaxReturnAndRegisterService h, CalculateWithholdingRequest b, CancellationToken ct) =>
        {
            var r = await h.CalculateWithholdingAsync(b.Kind, b.PartyRef, b.TaxDate, b.GrossAmount, b.TaxRate, b.CurrencyCode, b.RuleVersion, ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CalculateWithholding").RequireIdempotency("tax.withholding.calculate");
        TaxFctPitEndpoints.Map(g);
    }
}