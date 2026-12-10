using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Assets.Application;

namespace Erp.Api.Modules.Assets;

[Capability("AST-04")]
[Capability("AST-06")]
[Capability("AST-09")]
internal static class AssetsDepDisposalEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/depreciation", async (AssetDepreciationAndDisposalService h, Guid? assetId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListDepRunsAsync(assetId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListDepreciationRuns");
        g.MapPost("/depreciation/run", async (HttpContext http, AssetDepreciationAndDisposalService h, RunDepreciationRequest b, CancellationToken ct) =>
        {
            var r = await h.RunDepreciationAsync(b.AssetId, b.FiscalPeriodId, b.PeriodKey, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RunDepreciation").RequireIdempotency("ast.depreciation.run").WithEntityVersion();

        g.MapGet("/disposals", async (AssetDepreciationAndDisposalService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListDisposalsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListAssetDisposals");
        g.MapPost("/disposals", async (HttpContext http, AssetDepreciationAndDisposalService h, CreateDisposalRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateDisposalAsync(b.AssetId, b.DisposalDate, b.DisposalKind, b.ProceedsAmount, b.DisposalCost, b.RelatedParty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateAssetDisposal").RequireIdempotency("ast.disposal.create").WithEntityVersion();
        g.MapPost("/disposals/{id:guid}/approve", async (HttpContext http, AssetDepreciationAndDisposalService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAndPostDisposalAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveAssetDisposal").RequireIdempotency("ast.disposal.approve").WithEntityVersion(true);

        g.MapGet("/prepaid", async (PrepaidToolService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPrepaidToolItems");
        g.MapPost("/prepaid", async (HttpContext http, PrepaidToolService h, CreatePrepaidToolRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(b.LedgerId, b.Code, b.Name, b.ItemKind, b.CustodianUserId, b.LocationName, b.StartDate, b.TotalAmount, b.TotalPeriods, b.CurrencyCode, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreatePrepaidToolItem").RequireIdempotency("ast.prepaid.create").WithEntityVersion();
        g.MapPost("/prepaid/{id:guid}/allocate", async (HttpContext http, PrepaidToolService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.AllocatePeriodAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("AllocatePrepaidPeriod").RequireIdempotency("ast.prepaid.allocate").WithEntityVersion(true);
        g.MapPost("/prepaid/{id:guid}/transition", async (HttpContext http, PrepaidToolService h, Guid id, TransitionCcdcRequest b, CancellationToken ct) =>
        {
            var r = await h.TransitionCcdcAsync(id, http.Request.RequireIfMatch(), b.TargetStatus, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("TransitionCcdcItem").RequireIdempotency("ast.ccdc.transition").WithEntityVersion(true);
    }
}
