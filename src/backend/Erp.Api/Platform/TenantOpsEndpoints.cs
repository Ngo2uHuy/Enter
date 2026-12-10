using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Operations;

namespace Erp.Api.Platform;

[Capability("OPS-02")]
[Capability("OPS-03")]
[Capability("OPS-04")]
[Capability("OPS-05")]
[Capability("OPS-06")]
[Capability("OPS-08")]
internal static class TenantOpsEndpoints
{
    public static void Map(RouteGroupBuilder tenant)
    {
        var o = tenant.MapGroup("/operations").WithTags("Operations");
        o.MapGet("/alerts", async (PlatformBackupAndQuotaService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListAlertsAsync(limit ?? 50, ct).ConfigureAwait(false) }));
        o.MapGet("/backups", async (PlatformBackupAndQuotaService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListRestoresAsync(limit ?? 50, ct).ConfigureAwait(false) }));
        o.MapPost("/backups", async (HttpContext http, PlatformBackupAndQuotaService h, RequestRestoreRequest b, CancellationToken ct) =>
        {
            var r = await h.RequestRestoreAsync(b.BackupRef, b.PitrTargetAt, b.ChecksumSha256, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("ops.restore.req").WithEntityVersion();
        o.MapPost("/backups/{id:guid}/approve", async (HttpContext http, PlatformBackupAndQuotaService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveRestoreAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("ops.restore.app").WithEntityVersion(true);
        o.MapGet("/quotas", async (PlatformBackupAndQuotaService h, CancellationToken ct) => TypedResults.Ok(await h.GetQuotaAsync(ct).ConfigureAwait(false)));
        o.MapPut("/quotas", async (PlatformBackupAndQuotaService h, ConfigureQuotaRequest b, CancellationToken ct) => TypedResults.Ok(await h.ConfigureQuotaAsync(b.RpmLimit, b.BurstLimit, b.ConcurrencyLimit, ct).ConfigureAwait(false))).RequireIdempotency("ops.quota.cfg");
        o.MapGet("/jobs", async (PlatformBackupAndQuotaService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListJobsAsync(limit ?? 50, ct).ConfigureAwait(false) }));
        o.MapGet("/failover", async (PlatformResilienceAndSecurityService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListFailoverDrillsAsync(limit ?? 50, ct).ConfigureAwait(false) }));
        o.MapPost("/failover", async (HttpContext http, PlatformResilienceAndSecurityService h, RequestFailoverRequest b, CancellationToken ct) =>
        {
            var r = await h.RequestFailoverAsync(b.CellId, b.TargetRegion, b.Mode, b.RpoTargetSec, b.RtoTargetSec, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("ops.fo.req").WithEntityVersion();
        o.MapPost("/failover/{id:guid}/approve", async (HttpContext http, PlatformResilienceAndSecurityService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveFailoverAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("ops.fo.app").WithEntityVersion(true);
        o.MapGet("/security-scans", async (PlatformResilienceAndSecurityService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListSecurityEvidenceAsync(limit ?? 50, ct).ConfigureAwait(false) }));
        o.MapPost("/security-scans/{id:guid}/exception", async (HttpContext http, PlatformResilienceAndSecurityService h, Guid id, ApproveSecExceptionRequest b, CancellationToken ct) =>
        {
            var r = await h.ApproveSecurityExceptionAsync(id, http.Request.RequireIfMatch(), b.Reason, b.ValidDays, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("ops.sec.exc").WithEntityVersion(true);
    }
}
