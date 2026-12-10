using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Modules.Document.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Document;

public sealed partial class DocumentStore
{
    public async Task<IReadOnlyList<DocumentCommentDto>> ListCommentsAsync(string entityType, Guid entityId, bool includeRestricted, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, entity_type, entity_id, body, mentioned_user_ids, restricted, author_user_id, created_at FROM document.comment WHERE tenant_id = @tenant AND company_id = @company AND entity_type = @et AND entity_id = @eid AND (@inc OR NOT restricted) ORDER BY created_at DESC LIMIT @lim",
            r => new DocumentCommentDto(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), r.GetFieldValue<Guid[]>(4), r.GetBoolean(5), r.GetGuid(6), r.GetFieldValue<DateTimeOffset>(7)),
            ct, C(new SqlParam("et", entityType), new SqlParam("eid", entityId), new SqlParam("inc", includeRestricted), new SqlParam("lim", limit))).ConfigureAwait(false);

    public async Task<bool> AreActiveCompanyMembersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        if (userIds.Count == 0) return true;
        var n = await db.QuerySingleOrDefaultAsync("SELECT count(DISTINCT m.user_id) FROM identity.membership m JOIN identity.grant_assignment g ON g.tenant_id = m.tenant_id AND g.membership_id = m.id WHERE m.tenant_id = @tenant AND m.status = 'active' AND m.user_id = ANY(@uids) AND g.status = 'active' AND (g.company_id IS NULL OR g.company_id = @company)",
            r => r.GetInt64(0), ct, C(new SqlParam("uids", userIds.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid))).ConfigureAwait(false);
        return n == userIds.Count;
    }

    public Task InsertCommentAsync(DocumentCommentDto c, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO document.comment (tenant_id, company_id, id, entity_type, entity_id, body, mentioned_user_ids, restricted, author_user_id, created_at) VALUES (@tenant, @company, @id, @et, @eid, @body, @uids, @res, @by, @at)",
            ct, C(new SqlParam("id", c.Id), new SqlParam("et", c.EntityType), new SqlParam("eid", c.EntityId), new SqlParam("body", c.Body), new SqlParam("uids", c.MentionedUserIds.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid), new SqlParam("res", c.Restricted), new SqlParam("by", c.AuthorUserId), new SqlParam("at", c.CreatedAt)));

    public async Task<IReadOnlyList<DocumentTaskDto>> ListTasksAsync(string? status, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, entity_type, entity_id, title, assigned_to, created_by, due_at, status, completed_at, row_version FROM document.task WHERE tenant_id = @tenant AND company_id = @company AND (@st::text IS NULL OR status = @st) ORDER BY created_at DESC LIMIT @lim",
            ReadTask, ct, C(SqlParam.Text("st", status), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<DocumentTaskDto?> GetTaskAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, entity_type, entity_id, title, assigned_to, created_by, due_at, status, completed_at, row_version FROM document.task WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadTask, ct, C(new SqlParam("id", id)));

    public Task InsertTaskAsync(DocumentTaskDto t, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO document.task (tenant_id, company_id, id, entity_type, entity_id, title, assigned_to, created_by, due_at, status) VALUES (@tenant, @company, @id, @et, @eid, @title, @to, @by, @due, 'open')",
            ct, C(new SqlParam("id", t.Id), new SqlParam("et", t.EntityType), new SqlParam("eid", t.EntityId), new SqlParam("title", t.Title), new SqlParam("to", t.AssignedTo), new SqlParam("by", t.CreatedBy), new SqlParam("due", t.DueAt, NpgsqlDbType.TimestampTz)));

    public async Task UpdateTaskStatusAsync(DocumentTaskDto t, string status, DateTimeOffset? completedAt, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE document.task SET status = @st, completed_at = @at, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", t.Id), new SqlParam("ver", t.Version), new SqlParam("st", status), new SqlParam("at", completedAt, NpgsqlDbType.TimestampTz))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<DocumentSearchHitDto>> SearchAsync(string query, bool includeRestricted, int limit, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT 'file', id, entity_type, entity_id, file_name, content_type, classification, uploaded_at FROM document.file_asset WHERE tenant_id = @tenant AND company_id = @company AND status = 'active' AND scan_status <> 'quarantined' AND (@inc OR classification <> 'restricted') AND file_name ILIKE @pat "
            + "UNION ALL SELECT 'comment', id, entity_type, entity_id, entity_type, left(body, 140), CASE WHEN restricted THEN 'restricted' ELSE 'normal' END, created_at FROM document.comment WHERE tenant_id = @tenant AND company_id = @company AND (@inc OR NOT restricted) AND body ILIKE @pat ORDER BY 8 DESC LIMIT @lim",
            r => new DocumentSearchHitDto(r.GetString(0), r.GetGuid(1), r.GetString(2), r.GetGuid(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetFieldValue<DateTimeOffset>(7)),
            ct, C(new SqlParam("inc", includeRestricted), new SqlParam("pat", "%" + query + "%"), new SqlParam("lim", limit))).ConfigureAwait(false);

    private static DocumentTaskDto ReadTask(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), r.GetGuid(4), r.GetGuid(5), r.IsDBNull(6) ? null : r.GetFieldValue<DateTimeOffset>(6), r.GetString(7), r.IsDBNull(8) ? null : r.GetFieldValue<DateTimeOffset>(8), r.GetInt64(9));
}
