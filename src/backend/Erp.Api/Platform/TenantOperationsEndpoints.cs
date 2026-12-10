using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Operations;

namespace Erp.Api.Platform;

public sealed record RecordConsentRequest(string SubjectRef, string PurposeCode, string ConsentVersion, bool Granted);
public sealed record CreateDsrRequest(string RequestNo, string SubjectRef, string RequestKind, int SlaHours);
public sealed record ApproveDsrRequest(string ResolutionNote);
public sealed record RecordBreachRequest(string IncidentNo, string Severity, string AffectedSummary);
public sealed record DryRunImportRequest(string EntityType, string TemplateCode, string SourceFilename, string SourceSha256, long TotalRows, long ErrorRows, string ErrorsJson);
public sealed record RequestRestoreRequest(string BackupRef, DateTimeOffset PitrTargetAt, string ChecksumSha256);
public sealed record ConfigureQuotaRequest(long RpmLimit, long BurstLimit, long ConcurrencyLimit);
public sealed record RequestFailoverRequest(string CellId, string TargetRegion, string Mode, long RpoTargetSec, long RtoTargetSec);
public sealed record ApproveSecExceptionRequest(string Reason, int ValidDays);
public sealed record SaveWorkspacePrefRequest(string Density, string PinnedRoutesJson, string OnboardingStepsJson);

[Capability("GRC-09")]
[Capability("INT-01")]
[Capability("INT-04")]
public static class TenantOperationsEndpoints
{
    public static RouteGroupBuilder MapTenantOperations(this RouteGroupBuilder tenant)
    {
        var p = tenant.MapGroup("/privacy").WithTags("Privacy");
        p.MapGet("/consents", async (PrivacyGovernanceService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListConsentsAsync(limit ?? 50, ct).ConfigureAwait(false) }));
        p.MapPost("/consents", async (HttpContext http, PrivacyGovernanceService h, RecordConsentRequest b, CancellationToken ct) =>
        {
            var r = await h.RecordConsentAsync(b.SubjectRef, b.PurposeCode, b.ConsentVersion, b.Granted, ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("grc.privacy.consent");
        p.MapGet("/dsrs", async (PrivacyGovernanceService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListDsrsAsync(limit ?? 50, ct).ConfigureAwait(false) }));
        p.MapPost("/dsrs", async (HttpContext http, PrivacyGovernanceService h, CreateDsrRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateDsrAsync(b.RequestNo, b.SubjectRef, b.RequestKind, b.SlaHours, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("grc.privacy.dsr").WithEntityVersion();
        p.MapPost("/dsrs/{id:guid}/approve", async (HttpContext http, PrivacyGovernanceService h, Guid id, ApproveDsrRequest b, CancellationToken ct) =>
        {
            var r = await h.ApproveDsrAsync(id, http.Request.RequireIfMatch(), b.ResolutionNote, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("grc.privacy.dsr.approve").WithEntityVersion(true);
        p.MapGet("/breaches", async (PrivacyGovernanceService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListBreachesAsync(limit ?? 50, ct).ConfigureAwait(false) }));
        p.MapPost("/breaches", async (HttpContext http, PrivacyGovernanceService h, RecordBreachRequest b, CancellationToken ct) =>
        {
            var r = await h.RecordBreachAsync(b.IncidentNo, b.Severity, b.AffectedSummary, ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("grc.privacy.breach");
        p.MapGet("/dpas", async (PrivacyGovernanceService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListDpasAsync(limit ?? 50, ct).ConfigureAwait(false) }));

        var i = tenant.MapGroup("/integration").WithTags("Integration");
        i.MapGet("/imports", async (DataImportAndOutboxService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListImportsAsync(limit ?? 50, ct).ConfigureAwait(false) }));
        i.MapPost("/imports/dry-run", async (HttpContext http, DataImportAndOutboxService h, DryRunImportRequest b, CancellationToken ct) =>
        {
            var r = await h.DryRunAsync(b.EntityType, b.TemplateCode, b.SourceFilename, b.SourceSha256, b.TotalRows, b.ErrorRows, b.ErrorsJson, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("int.import.dry_run").WithEntityVersion();
        i.MapPost("/imports/{id:guid}/commit", async (HttpContext http, DataImportAndOutboxService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.CommitAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("int.import.commit").WithEntityVersion(true);
        i.MapGet("/outbox", async (DataImportAndOutboxService h, int? limit, CancellationToken ct) => TypedResults.Ok(new { items = await h.ListOutboxAsync(limit ?? 50, ct).ConfigureAwait(false) }));

        TenantOpsEndpoints.Map(tenant);
        return tenant;
    }
}
