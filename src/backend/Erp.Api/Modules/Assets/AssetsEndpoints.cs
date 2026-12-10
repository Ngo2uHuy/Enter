using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Assets.Application;

namespace Erp.Api.Modules.Assets;

public sealed record CreateDepPolicyRequest(string Code, string Name, string Method, int UsefulLifeMonths, string ResidualRate, DateOnly EffectiveFrom);
public sealed record CreateFixedAssetRequest(Guid LedgerId, string AssetCode, string Name, string AssetGroup, Guid PolicyId, Guid? SourceInvoiceId, Guid? CustodianUserId, string? LocationName, DateOnly CapitalizationDate, string OriginalCost, string ResidualValue, int UsefulLifeMonths, string CurrencyCode);
public sealed record AssignCustodianRequest(Guid? CustodianUserId, string? LocationName);
public sealed record RunDepreciationRequest(Guid AssetId, Guid FiscalPeriodId, string PeriodKey);
public sealed record CreateDisposalRequest(Guid AssetId, DateOnly DisposalDate, string DisposalKind, string ProceedsAmount, string DisposalCost, bool RelatedParty);
public sealed record CreatePrepaidToolRequest(Guid LedgerId, string Code, string Name, string ItemKind, Guid? CustodianUserId, string? LocationName, DateOnly StartDate, string TotalAmount, int TotalPeriods, string CurrencyCode);
public sealed record TransitionCcdcRequest(string TargetStatus);

[Capability("AST-01")]
[Capability("AST-02")]
[Capability("AST-03")]
public static class AssetsEndpoints
{
    public static RouteGroupBuilder MapCompanyAssets(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/assets").WithTags("Assets");
        g.MapGet("/policies", async (AssetLifecycleService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPoliciesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListDepreciationPolicies");
        g.MapPost("/policies", async (HttpContext http, AssetLifecycleService h, CreateDepPolicyRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePolicyAsync(b.Code, b.Name, b.Method, b.UsefulLifeMonths, b.ResidualRate, b.EffectiveFrom, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateDepreciationPolicy").RequireIdempotency("ast.policy.create").WithEntityVersion();
        g.MapPost("/policies/{id:guid}/approve", async (HttpContext http, AssetLifecycleService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApprovePolicyAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveDepreciationPolicy").RequireIdempotency("ast.policy.approve").WithEntityVersion(true);

        g.MapGet("/items", async (AssetLifecycleService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAssetsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListFixedAssets");
        g.MapPost("/items", async (HttpContext http, AssetLifecycleService h, CreateFixedAssetRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAssetAsync(b.LedgerId, b.AssetCode, b.Name, b.AssetGroup, b.PolicyId, b.SourceInvoiceId, b.CustodianUserId, b.LocationName, b.CapitalizationDate, b.OriginalCost, b.ResidualValue, b.UsefulLifeMonths, b.CurrencyCode, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateFixedAsset").RequireIdempotency("ast.asset.create").WithEntityVersion();
        g.MapPost("/items/{id:guid}/capitalize", async (HttpContext http, AssetLifecycleService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.CapitalizeAssetAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("CapitalizeFixedAsset").RequireIdempotency("ast.asset.capitalize").WithEntityVersion(true);
        g.MapPost("/items/{id:guid}/custodian", async (HttpContext http, AssetLifecycleService h, Guid id, AssignCustodianRequest b, CancellationToken ct) =>
        {
            var r = await h.AssignCustodianAsync(id, http.Request.RequireIfMatch(), b.CustodianUserId, b.LocationName, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("AssignAssetCustodian").RequireIdempotency("ast.asset.custodian").WithEntityVersion(true);

        AssetsDepDisposalEndpoints.Map(g);
        return company;
    }
}