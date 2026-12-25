using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.GlobalTier.Application;

namespace Erp.Api.Modules.GlobalTier;

public sealed record CreateResidencyRequest(string PolicyCode, string AllowedRegions, string ReleaseRing, bool PrivilegedTicketRequired);
public sealed record CreateRestatementRequest(string PackCode, string PeriodYm, int RestatementNo, string AsPublishedHash, string? RestatementReason, string EquityAdjustment);
public sealed record CreateAiPolicyRequest(string ProviderRegion, bool ConsentRequired, bool ExternalTransferAllowed, string MonthlyBudgetVnd, bool KillSwitchEnabled, string AssessmentKind);
public sealed record RecordCrossCellEventRequest(string CapabilityId, string CorrelationKey, long SequenceNo, string ManifestHash, string TargetRegion);

[Capability("FND-10"), Capability("CON-10"), Capability("EXT-08"), Capability("ICO-08")]
public static class GlobalTierEndpoints
{
    public static RouteGroupBuilder MapTenantGlobalTier(this RouteGroupBuilder tenant)
    {
        var g = tenant.MapGroup("/global").WithTags("GlobalTier");
        g.MapGet("/residency", async (GlobalTierService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListResidencyAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListResidencyPolicies");
        g.MapPost("/residency", async (HttpContext http, GlobalTierService h, CreateResidencyRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateResidencyPolicyAsync(b.PolicyCode, b.AllowedRegions, b.ReleaseRing, b.PrivilegedTicketRequired, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateResidencyPolicy").RequireIdempotency("global.residency.create").WithEntityVersion();

        g.MapGet("/restatements", async (GlobalTierService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListRestatementsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListRestatementPacks");
        g.MapPost("/restatements", async (HttpContext http, GlobalTierService h, CreateRestatementRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateRestatementPackAsync(b.PackCode, b.PeriodYm, b.RestatementNo, b.AsPublishedHash, b.RestatementReason, b.EquityAdjustment, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateRestatementPack").RequireIdempotency("global.restatement.create").WithEntityVersion();
        g.MapPost("/restatements/{id:guid}/lock", async (HttpContext http, GlobalTierService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAndLockRestatementAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("LockRestatementPack").RequireIdempotency("global.restatement.lock").WithEntityVersion(true);

        g.MapGet("/ai-governance", async (GlobalTierService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAiPoliciesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListAiGovernancePolicies");
        g.MapPost("/ai-governance", async (HttpContext http, GlobalTierService h, CreateAiPolicyRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAiPolicyAsync(b.ProviderRegion, b.ConsentRequired, b.ExternalTransferAllowed, b.MonthlyBudgetVnd, b.KillSwitchEnabled, b.AssessmentKind, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateAiGovernancePolicy").RequireIdempotency("global.ai_policy.create").WithEntityVersion();
        return tenant;
    }

    public static RouteGroupBuilder MapCompanyGlobalTier(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/global").WithTags("GlobalTierCompany");
        g.MapPost("/cross-cell-events", async (HttpContext http, GlobalTierService h, RecordCrossCellEventRequest b, CancellationToken ct) =>
        {
            var r = await h.RecordCrossCellEventAsync(b.CapabilityId, b.CorrelationKey, b.SequenceNo, b.ManifestHash, b.TargetRegion, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RecordCrossCellEvent").RequireIdempotency("global.cross_cell.create").WithEntityVersion();
        return company;
    }
}
