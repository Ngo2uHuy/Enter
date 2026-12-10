using Erp.Api.Http;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application;

namespace Erp.Api.Modules.Finance;

public sealed record RunTranslationRequest(Guid LedgerId, Guid FiscalPeriodId, string SourceCurrency, string ClosingRate, string AverageRate, string HistoricalRate, string Assets, string Liabilities, string Equity, string NetProfit, string PolicyVersion);
public sealed record CreateProvisionRequest(Guid LedgerId, Guid FiscalPeriodId, string ProvisionKind, string BasisSummary, string Amount, string CurrencyCode, string PolicyVersion);

[Capability("FIN-20")]
[Capability("FIN-21")]
public static class FinanceTranslationAndProvisionEndpoints
{
    public static RouteGroupBuilder MapFinanceTranslationAndProvisions(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/finance").WithTags("Finance");
        g.MapGet("/translations", async (FinanceReportingAndCloseService h, Guid? ledgerId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListTranslationsAsync(ledgerId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListTranslations");
        g.MapPost("/translations", async (HttpContext http, FinanceReportingAndCloseService h, RunTranslationRequest b, CancellationToken ct) =>
        {
            decimal P(string s) => DecimalText.TryParse(s, 8, 20, out var v) ? v : 0m;
            var r = await h.RunTranslationToVndAsync(b.LedgerId, b.FiscalPeriodId, b.SourceCurrency, b.ClosingRate, b.AverageRate, b.HistoricalRate, P(b.Assets), P(b.Liabilities), P(b.Equity), P(b.NetProfit), b.PolicyVersion, ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RunTranslationToVnd").RequireIdempotency("fin.translation.run");

        g.MapGet("/provisions", async (FinanceProvisionService h, Guid? ledgerId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(ledgerId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListProvisions");
        g.MapPost("/provisions", async (HttpContext http, FinanceProvisionService h, CreateProvisionRequest b, CancellationToken ct) =>
        {
            var r = await h.CalculateAsync(b.LedgerId, b.FiscalPeriodId, b.ProvisionKind, b.BasisSummary, b.Amount, b.CurrencyCode, b.PolicyVersion, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CalculateProvision").RequireIdempotency("fin.provision.calculate").WithEntityVersion();
        g.MapPost("/provisions/{id:guid}/approve", async (HttpContext http, FinanceProvisionService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveProvision").RequireIdempotency("fin.provision.approve").WithEntityVersion(true);
        return company;
    }
}
