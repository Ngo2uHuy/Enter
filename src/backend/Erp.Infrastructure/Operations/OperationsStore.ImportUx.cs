using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Operations;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Operations;

public sealed partial class OperationsStore
{
    private const string ImpSel = "SELECT id, entity_type, template_code, source_filename, source_sha256, mode, total_rows, error_rows, errors_json::text, status, created_by, committed_by, row_version FROM integration.import_job WHERE tenant_id = @tenant ";
    public async Task<IReadOnlyList<ImportJobDto>> ListImportJobsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(ImpSel + "ORDER BY created_at DESC LIMIT @lim", ReadImp, ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<ImportJobDto?> GetImportJobAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(ImpSel + "AND id = @id", ReadImp, ct, T(new SqlParam("id", id)));
    public Task InsertImportJobAsync(ImportJobDto j, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO integration.import_job (tenant_id, id, entity_type, template_code, source_filename, source_sha256, mode, total_rows, error_rows, errors_json, status, created_by) VALUES (@tenant, @id, @et, @tc, @fn, @sh, @md, @tr, @er, @ej::jsonb, @s, @by)",
            ct, T(new SqlParam("id", j.Id), new SqlParam("et", j.EntityType), new SqlParam("tc", j.TemplateCode), new SqlParam("fn", j.SourceFilename), new SqlParam("sh", j.SourceSha256), new SqlParam("md", j.Mode), new SqlParam("tr", j.TotalRows), new SqlParam("er", j.ErrorRows), new SqlParam("ej", j.ErrorsJson), new SqlParam("s", j.Status), new SqlParam("by", j.CreatedBy)));
    public async Task UpdateImportJobAsync(ImportJobDto j, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE integration.import_job SET mode = @md, status = @s, committed_by = @cb, row_version = row_version + 1 WHERE tenant_id = @tenant AND id = @id AND row_version = @ver",
            ct, T(new SqlParam("id", j.Id), new SqlParam("ver", j.Version), new SqlParam("md", j.Mode), new SqlParam("s", j.Status), new SqlParam("cb", j.CommittedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<OutboxSummaryDto>> ListOutboxAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT event_id, event_type, stream_id, CASE WHEN published_at IS NULL THEN 'pending' ELSE 'published' END, stream_seq::int, created_at FROM platform.outbox WHERE tenant_id = @tenant ORDER BY created_at DESC LIMIT @lim",
            r => new OutboxSummaryDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetFieldValue<DateTimeOffset>(5)), ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);

    public async Task<IReadOnlyList<JobSummaryDto>> ListJobsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, job_type, status, attempts::int, run_after FROM platform.job WHERE tenant_id = @tenant ORDER BY created_at DESC LIMIT @lim",
            r => new JobSummaryDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetFieldValue<DateTimeOffset>(4)), ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<UxWorkspacePreferenceDto?> GetWorkspacePrefAsync(Guid userId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT user_id, density, pinned_routes_json::text, onboarding_steps_json::text, row_version FROM platform.ux_workspace_preference WHERE tenant_id = @tenant AND company_id = @company AND user_id = @uid",
            r => new UxWorkspacePreferenceDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt64(4)), ct, C(new SqlParam("uid", userId)));
    public Task UpsertWorkspacePrefAsync(UxWorkspacePreferenceDto p, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.ux_workspace_preference (tenant_id, company_id, user_id, density, pinned_routes_json, onboarding_steps_json) VALUES (@tenant, @company, @uid, @dn, @pr::jsonb, @ob::jsonb) ON CONFLICT (tenant_id, company_id, user_id) DO UPDATE SET density = EXCLUDED.density, pinned_routes_json = EXCLUDED.pinned_routes_json, onboarding_steps_json = EXCLUDED.onboarding_steps_json, updated_at = now(), row_version = platform.ux_workspace_preference.row_version + 1",
            ct, C(new SqlParam("uid", p.UserId), new SqlParam("dn", p.Density), new SqlParam("pr", p.PinnedRoutesJson), new SqlParam("ob", p.OnboardingStepsJson)));

    private static ImportJobDto ReadImp(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt64(6), r.GetInt64(7), r.GetString(8), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
}
