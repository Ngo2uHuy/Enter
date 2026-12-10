using Erp.Api.Http;
using Erp.Api.Platform;
using Erp.Api.Security;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Cutover.Application;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Modules.Cutover;

public sealed record CreateCutoverApiRequest(Guid LedgerId, DateOnly CutoffDate, string SourceHash, string GlTotalDebit, string GlTotalCredit);
public sealed record AddCutoverDetailApiRequest(string SubledgerKind, string ControlAccountCode, string PartyOrItemRef, string Quantity, string Amount, string CurrencyCode);
public sealed record ReconcileCutoverApiRequest(IReadOnlyDictionary<string, string> GlControlBalances);

[Capability("INT-11")]
public static class CutoverEndpoints
{
    public static RouteGroupBuilder MapCompanyCutover(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/integration/cutover").WithTags("Cutover");
        g.MapGet("/batches", async (CutoverAdministration h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListBatchesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCutoverBatches");
        g.MapPost("/batches", async (HttpContext http, CutoverAdministration h, CreateCutoverApiRequest b, CancellationToken ct) =>
        {
            var r = await h.ImportGlOpeningAsync(new(b.LedgerId, b.CutoffDate, b.SourceHash, b.GlTotalDebit, b.GlTotalCredit, null), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("ImportGlOpening").RequireIdempotency("int.cutover.import").WithEntityVersion();
        g.MapGet("/batches/{batchId:guid}/details", async (CutoverAdministration h, Guid batchId, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListDetailsAsync(batchId, ct).ConfigureAwait(false) })).WithName("ListCutoverDetails");
        g.MapPost("/batches/{batchId:guid}/details", async (HttpContext http, CutoverAdministration h, Guid batchId, AddCutoverDetailApiRequest b, CancellationToken ct) =>
        {
            var r = await h.AddDetailItemAsync(new(batchId, b.SubledgerKind, b.ControlAccountCode, b.PartyOrItemRef, b.Quantity, b.Amount, b.CurrencyCode), ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("AddCutoverDetail").RequireIdempotency("int.cutover.detail");
        g.MapPost("/batches/{batchId:guid}/reconcile", async (HttpContext http, CutoverAdministration h, Guid batchId, ReconcileCutoverApiRequest b, CancellationToken ct) =>
        {
            var map = b.GlControlBalances.ToDictionary(kv => kv.Key, kv => DecimalText.TryParse(kv.Value, 8, 20, out var v) ? v : 0m, StringComparer.OrdinalIgnoreCase);
            var r = await h.ReconcileAsync(batchId, http.Request.RequireIfMatch(), map, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ReconcileCutoverBatch").RequireIdempotency("int.cutover.reconcile").WithEntityVersion(true);
        g.MapPost("/batches/{batchId:guid}/approve", async (HttpContext http, CutoverAdministration h, Guid batchId, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(batchId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveCutoverBatch").RequireIdempotency("int.cutover.approve").WithEntityVersion(true);
        g.MapPost("/batches/{batchId:guid}/lock", async (HttpContext http, CutoverAdministration h, Guid batchId, CancellationToken ct) =>
        {
            var r = await h.LockAsync(batchId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("LockCutoverBatch").RequireIdempotency("int.cutover.lock").WithEntityVersion(true);
        g.MapPost("/batches/{batchId:guid}/unlock", async (HttpContext http, CutoverAdministration h, Guid batchId, IamReasonRequest b, CancellationToken ct) =>
        {
            var sid = http.User.ToAuthenticatedPrincipal().SessionId ?? throw SessionErrors.Required();
            var r = await h.UnlockAsync(batchId, http.Request.RequireIfMatch(), b.Reason, sid, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("UnlockCutoverBatch").RequireIdempotency("int.cutover.unlock").WithEntityVersion(true);
        return company;
    }
}
