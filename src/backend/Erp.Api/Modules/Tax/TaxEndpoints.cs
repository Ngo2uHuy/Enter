using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Tax.Application;

namespace Erp.Api.Modules.Tax;

public sealed record CreateTaxCodeRequest(string CountryCode, string Code, string Name, string TaxKind, string Rate,
    string PriceMode, string RoundingMode, bool Recoverable, string AccountRole, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string LegalBasis);

[Capability("TAX-01")]
public static class TaxEndpoints
{
    public static RouteGroupBuilder MapCompanyTax(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/tax").WithTags("Tax");
        g.MapGet("/codes", async (TaxCodeAdministration h, DateOnly? effectiveOn, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(effectiveOn, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListTaxCodes");
        g.MapGet("/codes/effective", async (TaxCodeAdministration h, string code, DateOnly onDate, CancellationToken ct) =>
            TypedResults.Ok(await h.ResolveEffectiveAsync(code, onDate, ct).ConfigureAwait(false))).WithName("ResolveEffectiveTaxCode");
        g.MapPost("/codes", async (HttpContext http, TaxCodeAdministration h, CreateTaxCodeRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(new(b.CountryCode, b.Code, b.Name, b.TaxKind, b.Rate, b.PriceMode, b.RoundingMode, b.Recoverable, b.AccountRole, b.EffectiveFrom, b.EffectiveTo, b.LegalBasis), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateTaxCode").RequireIdempotency("tax.code.create").WithEntityVersion();
        g.MapPost("/codes/{taxCodeId:guid}/approve", async (HttpContext http, TaxCodeAdministration h, Guid taxCodeId, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(taxCodeId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveTaxCode").RequireIdempotency("tax.code.approve").WithEntityVersion(true);
        TaxComplianceEndpoints.Map(g);
        TaxReturnsEndpoints.Map(g);
        return company;
    }
}
