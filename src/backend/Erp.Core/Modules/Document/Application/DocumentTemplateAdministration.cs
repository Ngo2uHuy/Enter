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

[Capability("DOC-02")]
public sealed class DocumentTemplateAdministration(ITransactionRunner transactions, IDocumentStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<DocumentTemplateDto>> ListTemplatesAsync(string? documentType, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "1..100.");
        return transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(DocumentPermissions.TemplateView, c).ConfigureAwait(false); return await store.ListTemplatesAsync(documentType, limit, c).ConfigureAwait(false); }, ct);
    }

    public Task<DocumentTemplateDto> CreateTemplateAsync(SaveTemplateCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var code = Text(cmd.Code, "code", 64).ToUpperInvariant();
        var name = Text(cmd.Name, "name", 200);
        var docType = Text(cmd.DocumentType, "documentType", 64);
        var locale = Text(cmd.Locale, "locale", 16);
        var body = Text(cmd.TemplateBody, "templateBody", 32000);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.TemplateConfigure, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var ver = await store.GetLatestTemplateVersionAsync(code, ct).ConfigureAwait(false) + 1;
            var dto = new DocumentTemplateDto(ids.NewId(), code, name, docType, ver, locale, body, DocumentGuards.Sha256Hex(body), "draft", actor, null, 1);
            await store.InsertTemplateAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("doc.template.created", "doc.template", dto.Id, "DOC-02", $"v{ver}", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "doc.template", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<DocumentTemplateDto> ActivateTemplateAsync(Guid templateId, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.TemplateConfigure, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetTemplateAsync(templateId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("template"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "draft") throw new ErpException(new ErpError("doc.template.invalid_state", ErrorKind.Conflict, "Not draft."));
            await store.ActivateTemplateAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetTemplateAsync(templateId, ct).ConfigureAwait(false) ?? cur with { Status = "active", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("doc.template.activated", "doc.template", saved.Id, "DOC-02", "Activate", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "doc.template", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<RenderedSnapshotDto>> ListSnapshotsAsync(string? entityType, Guid? entityId, int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(DocumentPermissions.DocumentPrint, c).ConfigureAwait(false); return await store.ListSnapshotsAsync(entityType, entityId, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<RenderedSnapshotDto> IssueSnapshotAsync(IssueSnapshotCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var et = Text(cmd.EntityType, "entityType", 64);
        if (cmd.EntityId == Guid.Empty || cmd.TemplateId == Guid.Empty) throw Invalid("entityId", "Required.");
        var payload = Text(cmd.RenderedPayload, "renderedPayload", 64000);
        var uri = Text(cmd.StorageUri, "storageUri", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.DocumentPrint, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var tpl = await store.GetTemplateAsync(cmd.TemplateId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("template"));
            if (tpl.Status != "active") throw new ErpException(new ErpError("doc.template.not_active", ErrorKind.Conflict, "Template must be active."));
            var dto = new RenderedSnapshotDto(ids.NewId(), et, cmd.EntityId, tpl.Id, tpl.VersionNo, DocumentGuards.Sha256Hex(payload), uri, 0, false, actor, clock.UtcNow, 1);
            await store.InsertSnapshotAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("doc.snapshot.issued", "doc.snapshot", dto.Id, "DOC-02", "Issue original", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "doc.snapshot", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<RenderedSnapshotDto> ReprintAsync(Guid snapshotId, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.DocumentPrint, ct).ConfigureAwait(false);
            var cur = await store.GetSnapshotAsync(snapshotId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("snapshot"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            await store.IncrementSnapshotCopyAsync(cur, ct).ConfigureAwait(false);
            var saved = (await store.GetSnapshotAsync(snapshotId, ct).ConfigureAwait(false) ?? cur with { CopyCount = cur.CopyCount + 1, Version = cur.Version + 1 }) with { IsCopyWatermark = true };
            await audit.WriteAsync(new AuditEntry("doc.snapshot.reprinted", "doc.snapshot", saved.Id, "DOC-02", $"Copy #{saved.CopyCount}", After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "doc.snapshot", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("doc.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "doc.input.invalid", m));
}
