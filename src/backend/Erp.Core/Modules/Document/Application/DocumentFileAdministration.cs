using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Document.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Document.Application;

[Capability("DOC-01")]
public sealed class DocumentFileAdministration(ITransactionRunner transactions, IDocumentStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<FileAssetDto>> ListAsync(string? entityType, Guid? entityId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "1..100.");
        return transactions.ReadAsync(async c =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.FileView, c).ConfigureAwait(false);
            var canRestricted = await permissions.HasAsync(DocumentPermissions.SearchRestrictedView, c).ConfigureAwait(false)
                || await permissions.HasAsync(DocumentPermissions.FileRestrict, c).ConfigureAwait(false);
            return await store.ListFilesAsync(entityType, entityId, canRestricted, limit, c).ConfigureAwait(false);
        }, ct);
    }

    public Task<FileAssetDto> UploadAsync(UploadFileCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var et = Text(cmd.EntityType, "entityType", 64);
        if (cmd.EntityId == Guid.Empty) throw Invalid("entityId", "Required.");
        var name = Text(cmd.FileName, "fileName", 255);
        var mime = Text(cmd.ContentType, "contentType", 128);
        var sha = Text(cmd.Sha256Hash, "sha256Hash", 128);
        var uri = Text(cmd.StorageUri, "storageUri", 500);
        if (cmd.SizeBytes < 0 || cmd.SizeBytes > DocumentGuards.MaxFileSizeBytes)
            throw new ErpException(PlatformErrors.InvalidField("sizeBytes", "doc.file.oversize", "Exceeds 25 MB."));
        if (cmd.Classification is not ("normal" or "confidential" or "restricted")) throw Invalid("classification", "Invalid.");
        var scan = DocumentGuards.IsSafeContentType(mime, name) ? "clean" : "quarantined";
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.FileUpload, ct).ConfigureAwait(false);
            if (cmd.Classification == "restricted") await permissions.RequireAsync(DocumentPermissions.FileRestrict, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var ver = await store.GetNextFileVersionAsync(et, cmd.EntityId, name, ct).ConfigureAwait(false);
            var dto = new FileAssetDto(ids.NewId(), et, cmd.EntityId, cmd.EntityPosted, name, mime, cmd.SizeBytes, sha, uri, ver, cmd.Classification, scan, "active", actor, clock.UtcNow, 1);
            await store.InsertFileAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("doc.file.uploaded", "doc.file", dto.Id, "DOC-01", $"Upload v{ver} ({scan})", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "doc.file", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<FileAssetDto> GetForDownloadAsync(Guid fileId, CancellationToken ct)
        => transactions.ReadAsync(async c =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.FileDownload, c).ConfigureAwait(false);
            var f = await store.GetFileAsync(fileId, c).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("file"));
            if (f.Status != "active") throw new ErpException(PlatformErrors.NotFound("file"));
            if (f.ScanStatus == "quarantined") throw new ErpException(new ErpError("doc.file.quarantined", ErrorKind.Forbidden, "Quarantined file blocked."));
            if (f.Classification == "restricted" && !await permissions.HasAsync(DocumentPermissions.FileRestrict, c).ConfigureAwait(false)
                && !await permissions.HasAsync(DocumentPermissions.SearchRestrictedView, c).ConfigureAwait(false))
                throw new ErpException(PlatformErrors.Forbidden(DocumentPermissions.FileRestrict.Value));
            return f;
        }, ct);

    public Task<FileAssetDto> RestrictAsync(Guid fileId, long expectedVersion, string classification, CancellationToken cancellationToken)
    {
        if (classification is not ("normal" or "confidential" or "restricted")) throw Invalid("classification", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.FileRestrict, ct).ConfigureAwait(false);
            var cur = await store.GetFileAsync(fileId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("file"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            await store.UpdateFileClassificationAsync(cur, classification, ct).ConfigureAwait(false);
            var saved = await store.GetFileAsync(fileId, ct).ConfigureAwait(false) ?? cur with { Classification = classification, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("doc.file.classified", "doc.file", saved.Id, "DOC-01", classification, Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "doc.file", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    public Task<FileAssetDto> SoftDeleteAsync(Guid fileId, long expectedVersion, string reason, CancellationToken cancellationToken)
    {
        var clean = Text(reason, "reason", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.FileDelete, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetFileAsync(fileId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("file"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.EntityPosted) throw new ErpException(new ErpError("doc.file.posted_delete_forbidden", ErrorKind.Conflict, "Cannot delete attachment of posted document."));
            await store.SoftDeleteFileAsync(cur, actor, clean, ct).ConfigureAwait(false);
            var saved = await store.GetFileAsync(fileId, ct).ConfigureAwait(false) ?? cur with { Status = "soft_deleted", Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("doc.file.deleted", "doc.file", saved.Id, "DOC-01", clean, Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "doc.file", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("doc.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "doc.input.invalid", m));
}
