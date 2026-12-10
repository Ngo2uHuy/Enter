using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Document.Application;
using Erp.Core.Modules.Document.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.Document;

public sealed partial class DocumentStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IDocumentStore
{
    private const string FileSel = "SELECT id, entity_type, entity_id, entity_posted, file_name, content_type, size_bytes, sha256_hash, storage_uri, version_no, classification, scan_status, status, uploaded_by, uploaded_at, row_version FROM document.file_asset WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<FileAssetDto>> ListFilesAsync(string? entityType, Guid? entityId, bool includeRestricted, int limit, CancellationToken ct)
        => await db.QueryAsync(FileSel + "AND status = 'active' AND (@et::text IS NULL OR entity_type = @et) AND (@eid::uuid IS NULL OR entity_id = @eid) AND (@inc OR classification <> 'restricted') ORDER BY uploaded_at DESC LIMIT @lim",
            ReadFile, ct, C(SqlParam.Text("et", entityType), SqlParam.Uuid("eid", entityId), new SqlParam("inc", includeRestricted), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<FileAssetDto?> GetFileAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(FileSel + "AND id = @id", ReadFile, ct, C(new SqlParam("id", id)));

    public async Task<long> GetNextFileVersionAsync(string entityType, Guid entityId, string fileName, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT coalesce(max(version_no), 0) + 1 FROM document.file_asset WHERE tenant_id = @tenant AND company_id = @company AND entity_type = @et AND entity_id = @eid AND file_name = @fn",
            r => r.GetInt64(0), ct, C(new SqlParam("et", entityType), new SqlParam("eid", entityId), new SqlParam("fn", fileName))).ConfigureAwait(false);

    public Task InsertFileAsync(FileAssetDto f, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO document.file_asset (tenant_id, company_id, id, entity_type, entity_id, entity_posted, file_name, content_type, size_bytes, sha256_hash, storage_uri, version_no, classification, scan_status, status, uploaded_by, uploaded_at) VALUES (@tenant, @company, @id, @et, @eid, @ep, @fn, @ct, @sz, @sha, @uri, @vn, @cls, @sc, @st, @by, @at)",
            ct, C(new SqlParam("id", f.Id), new SqlParam("et", f.EntityType), new SqlParam("eid", f.EntityId), new SqlParam("ep", f.EntityPosted), new SqlParam("fn", f.FileName), new SqlParam("ct", f.ContentType), new SqlParam("sz", f.SizeBytes), new SqlParam("sha", f.Sha256Hash), new SqlParam("uri", f.StorageUri), new SqlParam("vn", f.VersionNo), new SqlParam("cls", f.Classification), new SqlParam("sc", f.ScanStatus), new SqlParam("st", f.Status), new SqlParam("by", f.UploadedBy), new SqlParam("at", f.UploadedAt)));

    public async Task UpdateFileClassificationAsync(FileAssetDto f, string classification, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE document.file_asset SET classification = @cls, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", f.Id), new SqlParam("ver", f.Version), new SqlParam("cls", classification))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task SoftDeleteFileAsync(FileAssetDto f, Guid deletedBy, string reason, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE document.file_asset SET status = 'soft_deleted', deleted_by = @by, deleted_at = clock_timestamp(), delete_reason = @rsn, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", f.Id), new SqlParam("ver", f.Version), new SqlParam("by", deletedBy), new SqlParam("rsn", reason))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static FileAssetDto ReadFile(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetBoolean(3), r.GetString(4), r.GetString(5), r.GetInt64(6), r.GetString(7), r.GetString(8), r.GetInt64(9), r.GetString(10), r.GetString(11), r.GetString(12), r.GetGuid(13), r.GetFieldValue<DateTimeOffset>(14), r.GetInt64(15));
}
