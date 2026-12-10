using Erp.Api.Http;
using Erp.Api.Platform;
using Erp.Api.Security;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Document.Application;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Modules.Document;

public sealed record UploadFileRequest(string EntityType, Guid EntityId, bool EntityPosted, string FileName, string ContentType, long SizeBytes, string Sha256Hash, string StorageUri, string Classification);
public sealed record ClassifyFileRequest(string Classification);
public sealed record CreateTemplateRequest(string Code, string Name, string DocumentType, string Locale, string TemplateBody);
public sealed record IssueSnapshotRequest(string EntityType, Guid EntityId, Guid TemplateId, string RenderedPayload, string StorageUri);
public sealed record CreateCommentRequest(string EntityType, Guid EntityId, string Body, IReadOnlyList<Guid>? MentionedUserIds, bool Restricted);
public sealed record CreateTaskRequest(string EntityType, Guid EntityId, string Title, Guid AssignedTo, DateTimeOffset? DueAt);
public sealed record RegisterCertificateRequest(string ProviderCode, string CertificateSerial, string SubjectName, string IssuerName, string VaultKeyRef, Guid SignerUserId, DateTimeOffset ValidFrom, DateTimeOffset ValidTo);
public sealed record CreateSignatureApiRequest(string EntityType, Guid EntityId, string DocumentSha256, Guid CertificateId);
public sealed record SignatureCallbackRequest(string CallbackDedupKey, string Status, string? ProviderRequestId, string? EvidenceHash, string? ErrorCode);

[Capability("DOC-01")]
[Capability("DOC-02")]
[Capability("DOC-03")]
[Capability("DOC-04")]
[Capability("DOC-06")]
public static class DocumentEndpoints
{
    public static RouteGroupBuilder MapCompanyDocuments(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/documents").WithTags("Documents");
        g.MapGet("/files", async (DocumentFileAdministration h, string? entityType, Guid? entityId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(entityType, entityId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListDocumentFiles");
        g.MapPost("/files", async (HttpContext http, DocumentFileAdministration h, UploadFileRequest b, CancellationToken ct) =>
        {
            var r = await h.UploadAsync(new(b.EntityType, b.EntityId, b.EntityPosted, b.FileName, b.ContentType, b.SizeBytes, b.Sha256Hash, b.StorageUri, b.Classification), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("UploadDocumentFile").RequireIdempotency("doc.file.upload").WithEntityVersion();
        g.MapGet("/files/{fileId:guid}/download", async (DocumentFileAdministration h, Guid fileId, CancellationToken ct) =>
            TypedResults.Ok(await h.GetForDownloadAsync(fileId, ct).ConfigureAwait(false))).WithName("DownloadDocumentFile");
        g.MapPost("/files/{fileId:guid}/restrict", async (HttpContext http, DocumentFileAdministration h, Guid fileId, ClassifyFileRequest b, CancellationToken ct) =>
        {
            var r = await h.RestrictAsync(fileId, http.Request.RequireIfMatch(), b.Classification, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("RestrictDocumentFile").RequireIdempotency("doc.file.restrict").WithEntityVersion(true);
        g.MapPost("/files/{fileId:guid}/delete", async (HttpContext http, DocumentFileAdministration h, Guid fileId, IamReasonRequest b, CancellationToken ct) =>
        {
            var r = await h.SoftDeleteAsync(fileId, http.Request.RequireIfMatch(), b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("DeleteDocumentFile").RequireIdempotency("doc.file.delete").WithEntityVersion(true);
        MapTemplatesAndCollab(g);
        return company;
    }

    private static void MapTemplatesAndCollab(RouteGroupBuilder g)
    {
        g.MapGet("/templates", async (DocumentTemplateAdministration h, string? documentType, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListTemplatesAsync(documentType, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListDocumentTemplates");
        g.MapPost("/templates", async (HttpContext http, DocumentTemplateAdministration h, CreateTemplateRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateTemplateAsync(new(b.Code, b.Name, b.DocumentType, b.Locale, b.TemplateBody), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateDocumentTemplate").RequireIdempotency("doc.template.create").WithEntityVersion();
        g.MapPost("/templates/{templateId:guid}/activate", async (HttpContext http, DocumentTemplateAdministration h, Guid templateId, CancellationToken ct) =>
        {
            var r = await h.ActivateTemplateAsync(templateId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ActivateDocumentTemplate").RequireIdempotency("doc.template.activate").WithEntityVersion(true);
        g.MapGet("/snapshots", async (DocumentTemplateAdministration h, string? entityType, Guid? entityId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListSnapshotsAsync(entityType, entityId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListRenderedSnapshots");
        g.MapPost("/snapshots", async (HttpContext http, DocumentTemplateAdministration h, IssueSnapshotRequest b, CancellationToken ct) =>
        {
            var r = await h.IssueSnapshotAsync(new(b.EntityType, b.EntityId, b.TemplateId, b.RenderedPayload, b.StorageUri), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("IssueRenderedSnapshot").RequireIdempotency("doc.snapshot.issue").WithEntityVersion();
        g.MapPost("/snapshots/{snapshotId:guid}/reprint", async (HttpContext http, DocumentTemplateAdministration h, Guid snapshotId, CancellationToken ct) =>
        {
            var r = await h.ReprintAsync(snapshotId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ReprintRenderedSnapshot").RequireIdempotency("doc.snapshot.reprint").WithEntityVersion(true);
        g.MapGet("/comments", async (DocumentCollaborationService h, string entityType, Guid entityId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListCommentsAsync(entityType, entityId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListDocumentComments");
        g.MapPost("/comments", async (HttpContext http, DocumentCollaborationService h, CreateCommentRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateCommentAsync(new(b.EntityType, b.EntityId, b.Body, b.MentionedUserIds, b.Restricted), ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateDocumentComment").RequireIdempotency("doc.comment.create");
        g.MapGet("/tasks", async (DocumentCollaborationService h, string? status, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListTasksAsync(status, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListDocumentTasks");
        g.MapPost("/tasks", async (HttpContext http, DocumentCollaborationService h, CreateTaskRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateTaskAsync(new(b.EntityType, b.EntityId, b.Title, b.AssignedTo, b.DueAt), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateDocumentTask").RequireIdempotency("doc.task.create").WithEntityVersion();
        g.MapGet("/search", async (DocumentCollaborationService h, string q, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.SearchAsync(q, limit ?? 50, ct).ConfigureAwait(false) })).WithName("SearchDocuments");
        DocumentSigningEndpoints.MapSigning(g);
    }
}
