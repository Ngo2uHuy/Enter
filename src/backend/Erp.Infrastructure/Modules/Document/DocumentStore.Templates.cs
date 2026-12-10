using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Modules.Document.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.Document;

public sealed partial class DocumentStore
{
    private const string TplSel = "SELECT id, code, name, document_type, version_no, locale, template_body, checksum, status, created_by, approved_by, row_version FROM document.template WHERE tenant_id = @tenant AND company_id = @company ";
    private const string SnapSel = "SELECT id, entity_type, entity_id, template_id, template_version, rendered_sha256, storage_uri, copy_count, issued_by, issued_at, row_version FROM document.rendered_snapshot WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<DocumentTemplateDto>> ListTemplatesAsync(string? documentType, int limit, CancellationToken ct)
        => await db.QueryAsync(TplSel + "AND (@dt::text IS NULL OR document_type = @dt) ORDER BY code, version_no DESC LIMIT @lim",
            ReadTemplate, ct, C(SqlParam.Text("dt", documentType), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<DocumentTemplateDto?> GetTemplateAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(TplSel + "AND id = @id", ReadTemplate, ct, C(new SqlParam("id", id)));

    public async Task<long> GetLatestTemplateVersionAsync(string code, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT coalesce(max(version_no), 0) FROM document.template WHERE tenant_id = @tenant AND company_id = @company AND code = @code",
            r => r.GetInt64(0), ct, C(new SqlParam("code", code))).ConfigureAwait(false);

    public Task InsertTemplateAsync(DocumentTemplateDto t, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO document.template (tenant_id, company_id, id, code, name, document_type, version_no, locale, template_body, checksum, status, created_by) VALUES (@tenant, @company, @id, @code, @name, @dt, @vn, @loc, @body, @sum, 'draft', @by)",
            ct, C(new SqlParam("id", t.Id), new SqlParam("code", t.Code), new SqlParam("name", t.Name), new SqlParam("dt", t.DocumentType), new SqlParam("vn", t.VersionNo), new SqlParam("loc", t.Locale), new SqlParam("body", t.TemplateBody), new SqlParam("sum", t.Checksum), new SqlParam("by", t.CreatedBy)));

    public async Task ActivateTemplateAsync(DocumentTemplateDto t, Guid approvedBy, CancellationToken ct)
    {
        await db.ExecuteAsync("UPDATE document.template SET status = 'superseded', row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND code = @code AND status = 'active'", ct, C(new SqlParam("code", t.Code))).ConfigureAwait(false);
        var n = await db.ExecuteAsync("UPDATE document.template SET status = 'active', approved_by = @by, approved_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver AND status = 'draft'", ct, C(new SqlParam("id", t.Id), new SqlParam("ver", t.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<RenderedSnapshotDto>> ListSnapshotsAsync(string? entityType, Guid? entityId, int limit, CancellationToken ct)
        => await db.QueryAsync(SnapSel + "AND (@et::text IS NULL OR entity_type = @et) AND (@eid::uuid IS NULL OR entity_id = @eid) ORDER BY issued_at DESC LIMIT @lim",
            ReadSnapshot, ct, C(SqlParam.Text("et", entityType), SqlParam.Uuid("eid", entityId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<RenderedSnapshotDto?> GetSnapshotAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(SnapSel + "AND id = @id", ReadSnapshot, ct, C(new SqlParam("id", id)));

    public Task InsertSnapshotAsync(RenderedSnapshotDto s, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO document.rendered_snapshot (tenant_id, company_id, id, entity_type, entity_id, template_id, template_version, rendered_sha256, storage_uri, copy_count, issued_by, issued_at) VALUES (@tenant, @company, @id, @et, @eid, @tid, @tv, @sha, @uri, 0, @by, @at)",
            ct, C(new SqlParam("id", s.Id), new SqlParam("et", s.EntityType), new SqlParam("eid", s.EntityId), new SqlParam("tid", s.TemplateId), new SqlParam("tv", s.TemplateVersion), new SqlParam("sha", s.RenderedSha256), new SqlParam("uri", s.StorageUri), new SqlParam("by", s.IssuedBy), new SqlParam("at", s.IssuedAt)));

    public async Task IncrementSnapshotCopyAsync(RenderedSnapshotDto s, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE document.rendered_snapshot SET copy_count = copy_count + 1, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", s.Id), new SqlParam("ver", s.Version))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static DocumentTemplateDto ReadTemplate(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt64(4), r.GetString(5), r.GetString(6), r.GetString(7), r.GetString(8), r.GetGuid(9), r.GetNullableGuid(10), r.GetInt64(11));
    private static RenderedSnapshotDto ReadSnapshot(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), r.GetInt64(4), r.GetString(5), r.GetString(6), r.GetInt64(7), r.GetInt64(7) > 0, r.GetGuid(8), r.GetFieldValue<DateTimeOffset>(9), r.GetInt64(10));
}
