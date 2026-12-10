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

[Capability("DOC-03")]
[Capability("DOC-04")]
public sealed class DocumentCollaborationService(ITransactionRunner transactions, IDocumentStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<DocumentCommentDto>> ListCommentsAsync(string entityType, Guid entityId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "1..100.");
        return transactions.ReadAsync(async c =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.CommentView, c).ConfigureAwait(false);
            var canRestricted = await permissions.HasAsync(DocumentPermissions.SearchRestrictedView, c).ConfigureAwait(false);
            return await store.ListCommentsAsync(entityType, entityId, canRestricted, limit, c).ConfigureAwait(false);
        }, ct);
    }

    public Task<DocumentCommentDto> CreateCommentAsync(CreateCommentCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var et = Text(cmd.EntityType, "entityType", 64);
        if (cmd.EntityId == Guid.Empty) throw Invalid("entityId", "Required.");
        var body = Text(cmd.Body, "body", 4000);
        var mentions = (cmd.MentionedUserIds ?? []).Where(x => x != Guid.Empty).Distinct().ToArray();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.CommentCreate, ct).ConfigureAwait(false);
            if (mentions.Length > 0 && !await store.AreActiveCompanyMembersAsync(mentions, ct).ConfigureAwait(false))
                throw new ErpException(new ErpError("doc.comment.mention_out_of_scope", ErrorKind.Forbidden, "Mentioned user out of company scope."));
            var actor = scopes.Current.RequiredUser.Value;
            var dto = new DocumentCommentDto(ids.NewId(), et, cmd.EntityId, body, mentions, cmd.Restricted, actor, clock.UtcNow);
            await store.InsertCommentAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("doc.comment.created", "doc.comment", dto.Id, "DOC-03", "Create comment", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "doc.comment", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<DocumentTaskDto>> ListTasksAsync(string? status, int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(DocumentPermissions.CommentView, c).ConfigureAwait(false); return await store.ListTasksAsync(status, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<DocumentTaskDto> CreateTaskAsync(CreateTaskCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var et = Text(cmd.EntityType, "entityType", 64);
        if (cmd.EntityId == Guid.Empty || cmd.AssignedTo == Guid.Empty) throw Invalid("assignedTo", "Required.");
        var title = Text(cmd.Title, "title", 200);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.TaskCreate, ct).ConfigureAwait(false);
            await permissions.RequireAsync(DocumentPermissions.TaskAssign, ct).ConfigureAwait(false);
            if (!await store.AreActiveCompanyMembersAsync([cmd.AssignedTo], ct).ConfigureAwait(false))
                throw new ErpException(new ErpError("doc.task.assignee_out_of_scope", ErrorKind.Forbidden, "Assignee out of company scope."));
            var actor = scopes.Current.RequiredUser.Value;
            var dto = new DocumentTaskDto(ids.NewId(), et, cmd.EntityId, title, cmd.AssignedTo, actor, cmd.DueAt, "open", null, 1);
            await store.InsertTaskAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("doc.task.created", "doc.task", dto.Id, "DOC-03", title, After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "doc.task", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<DocumentSearchHitDto>> SearchAsync(string query, int limit, CancellationToken ct)
    {
        var q = Text(query, "q", 200);
        if (limit is < 1 or > 100) throw Invalid("limit", "1..100.");
        return transactions.ReadAsync(async c =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.SearchQuery, c).ConfigureAwait(false);
            var canRestricted = await permissions.HasAsync(DocumentPermissions.SearchRestrictedView, c).ConfigureAwait(false);
            var hits = await store.SearchAsync(q, canRestricted, limit, c).ConfigureAwait(false);
            return canRestricted ? hits : hits.Where(h => !string.Equals(h.Classification, "restricted", StringComparison.OrdinalIgnoreCase)).ToList();
        }, ct);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("doc.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "doc.input.invalid", m));
}
