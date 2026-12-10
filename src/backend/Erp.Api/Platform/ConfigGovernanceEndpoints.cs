using Erp.Api.Http;
using Erp.Api.Security;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Configuration;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Platform;

public sealed record CaptureSnapshotRequest(string DocumentType, Guid DocumentId);
public sealed record MigrateInflightRequest(string DocumentType, Guid DocumentId, string DocumentState, Guid FromSnapshotId, string Reason);
public sealed record CreateSecretRequest(string Code, string Name, string Provider, string VaultUri, string OwnerRole, int RotationDays, DateTimeOffset? ExpiresAt, string Reason);
public sealed record RotateSecretRequest(string VaultUri, DateTimeOffset? ExpiresAt, string Reason);
public sealed record RequestRevealRequest(string TicketRef, int LeaseMinutes, string Reason);

[Capability("CFG-11")]
[Capability("CFG-13")]
public static class ConfigGovernanceEndpoints
{
    public static RouteGroupBuilder MapCompanyConfigSnapshots(this RouteGroupBuilder company)
    {
        var grp = company.MapGroup("/configuration/snapshots").WithTags("Configuration");
        grp.MapGet("", async (ConfigSnapshotAdministration h, string? documentType, Guid? documentId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListSnapshotsAsync(documentType, documentId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPolicySnapshots");
        grp.MapPost("", async (HttpContext http, ConfigSnapshotAdministration h, CaptureSnapshotRequest b, CancellationToken ct) =>
        {
            var r = await h.CaptureAsync(new(b.DocumentType, b.DocumentId), ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CapturePolicySnapshot").RequireIdempotency("cfg.snapshot.capture");
        grp.MapPost("/migrate-inflight", async (HttpContext http, ConfigSnapshotAdministration h, MigrateInflightRequest b, CancellationToken ct) =>
        {
            var r = await h.MigrateInflightAsync(new(b.DocumentType, b.DocumentId, b.DocumentState, b.FromSnapshotId, b.Reason), ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("MigrateInflightSnapshot").RequireIdempotency("cfg.snapshot.migrate");
        return company;
    }

    public static RouteGroupBuilder MapTenantSecretReferences(this RouteGroupBuilder tenant)
    {
        var grp = tenant.MapGroup("/configuration/secrets").WithTags("Configuration");
        grp.MapGet("", async (SecretReferenceAdministration h, string? afterCode, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListAsync(afterCode, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<SecretReference>(items, items.Count == s ? items[^1].Code : null));
        }).WithName("ListSecretReferences");
        grp.MapPost("", async (HttpContext http, SecretReferenceAdministration h, CreateSecretRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(new(b.Code, b.Name, b.Provider, b.VaultUri, b.OwnerRole, b.RotationDays, b.ExpiresAt, b.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateSecretReference").RequireIdempotency("cfg.secret.create").WithEntityVersion();
        grp.MapPost("/{secretId:guid}/rotate", async (HttpContext http, SecretReferenceAdministration h, Guid secretId, RotateSecretRequest b, CancellationToken ct) =>
        {
            var r = await h.RotateAsync(new(secretId, http.Request.RequireIfMatch(), b.VaultUri, b.ExpiresAt, b.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("RotateSecretReference").RequireIdempotency("cfg.secret.rotate").WithEntityVersion(true);
        grp.MapPost("/{secretId:guid}/revoke", async (HttpContext http, SecretReferenceAdministration h, Guid secretId, IamReasonRequest b, CancellationToken ct) =>
        {
            var r = await h.RevokeAsync(secretId, http.Request.RequireIfMatch(), b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("RevokeSecretReference").RequireIdempotency("cfg.secret.revoke").WithEntityVersion(true);
        grp.MapPost("/{secretId:guid}/reveal", async (HttpContext http, SecretReferenceAdministration h, Guid secretId, RequestRevealRequest b, CancellationToken ct) =>
            TypedResults.Ok(await h.RequestBreakGlassRevealAsync(new(secretId, b.TicketRef, b.LeaseMinutes, b.Reason),
                http.User.ToAuthenticatedPrincipal().SessionId ?? throw SessionErrors.Required(), ct).ConfigureAwait(false)))
            .WithName("RevealSecretReference");
        return tenant;
    }
}
