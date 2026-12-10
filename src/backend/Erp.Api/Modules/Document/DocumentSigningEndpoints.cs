using Erp.Api.Http;
using Erp.Api.Security;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Document.Application;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Modules.Document;

[Capability("DOC-06")]
internal static class DocumentSigningEndpoints
{
    public static void MapSigning(RouteGroupBuilder g)
    {
        g.MapGet("/certificates", async (DocumentSigningAdministration h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListCertificatesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListSigningCertificates");
        g.MapPost("/certificates", async (HttpContext http, DocumentSigningAdministration h, RegisterCertificateRequest b, CancellationToken ct) =>
        {
            var r = await h.RegisterCertificateAsync(new(b.ProviderCode, b.CertificateSerial, b.SubjectName, b.IssuerName, b.VaultKeyRef, b.SignerUserId, b.ValidFrom, b.ValidTo), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RegisterSigningCertificate").RequireIdempotency("doc.cert.register").WithEntityVersion();
        g.MapPost("/certificates/{certId:guid}/approve", async (HttpContext http, DocumentSigningAdministration h, Guid certId, CancellationToken ct) =>
        {
            var r = await h.ApproveCertificateAsync(certId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveSigningCertificate").RequireIdempotency("doc.cert.approve").WithEntityVersion(true);
        g.MapGet("/signatures", async (DocumentSigningAdministration h, string? entityType, Guid? entityId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListSignatureRequestsAsync(entityType, entityId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListSignatureRequests");
        g.MapPost("/signatures", async (HttpContext http, DocumentSigningAdministration h, CreateSignatureApiRequest b, CancellationToken ct) =>
        {
            var r = await h.RequestSignatureAsync(new(b.EntityType, b.EntityId, b.DocumentSha256, b.CertificateId), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateSignatureRequest").RequireIdempotency("doc.sign.request").WithEntityVersion();
        g.MapPost("/signatures/{requestId:guid}/execute", async (HttpContext http, DocumentSigningAdministration h, Guid requestId, CancellationToken ct) =>
        {
            var sid = http.User.ToAuthenticatedPrincipal().SessionId ?? throw SessionErrors.Required();
            var r = await h.ExecuteSignatureAsync(requestId, http.Request.RequireIfMatch(), sid, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ExecuteSignatureRequest").RequireIdempotency("doc.sign.execute").WithEntityVersion(true);
        g.MapPost("/signatures/{requestId:guid}/callback", async (DocumentSigningAdministration h, Guid requestId, SignatureCallbackRequest b, CancellationToken ct) =>
            TypedResults.Ok(await h.ApplyProviderCallbackAsync(new(requestId, b.CallbackDedupKey, b.Status, b.ProviderRequestId, b.EvidenceHash, b.ErrorCode), ct).ConfigureAwait(false)))
            .WithName("ApplySignatureCallback");
    }
}
