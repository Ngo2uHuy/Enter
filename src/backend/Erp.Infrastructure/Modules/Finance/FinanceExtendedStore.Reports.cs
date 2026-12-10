using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

public sealed partial class FinanceExtendedStore
{
    public async Task<IReadOnlyList<StatutoryReportRunDto>> ListStatutoryReportsAsync(string? regimeId, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, ledger_id, regime_id, report_role, fiscal_year, period_from, period_to, policy_version, snapshot_sha256, payload_json::text, status, generated_by, approved_by, row_version FROM finance.statutory_report_run WHERE tenant_id = @tenant AND company_id = @company AND (@r::text IS NULL OR regime_id = @r) ORDER BY created_at DESC LIMIT @lim", ReadStat, ct, C(SqlParam.Text("r", regimeId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<StatutoryReportRunDto?> GetStatutoryReportAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, ledger_id, regime_id, report_role, fiscal_year, period_from, period_to, policy_version, snapshot_sha256, payload_json::text, status, generated_by, approved_by, row_version FROM finance.statutory_report_run WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadStat, ct, C(new SqlParam("id", id)));

    public Task InsertStatutoryReportAsync(StatutoryReportRunDto s, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.statutory_report_run (tenant_id, company_id, id, ledger_id, regime_id, report_role, fiscal_year, period_from, period_to, policy_version, snapshot_sha256, payload_json, status, generated_by) VALUES (@tenant, @company, @id, @lid, @reg, @role, @fy, @pf, @pt, @pv, @sha, @pj::jsonb, 'generated', @by)",
            ct, C(new SqlParam("id", s.Id), new SqlParam("lid", s.LedgerId), new SqlParam("reg", s.RegimeId), new SqlParam("role", s.ReportRole), new SqlParam("fy", (long)s.FiscalYear), new SqlParam("pf", s.PeriodFrom, NpgsqlDbType.Date), new SqlParam("pt", s.PeriodTo, NpgsqlDbType.Date), new SqlParam("pv", s.PolicyVersion), new SqlParam("sha", s.SnapshotSha256), new SqlParam("pj", s.PayloadJson), new SqlParam("by", s.GeneratedBy)));

    public async Task ApproveStatutoryReportAsync(StatutoryReportRunDto s, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.statutory_report_run SET status = 'approved', approved_by = @by, approved_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", s.Id), new SqlParam("ver", s.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ClosingEntryRunDto>> ListClosingRunsAsync(Guid? ledgerId, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, ledger_id, fiscal_period_id, closing_kind, net_result, status, journal_id, created_by, approved_by, posted_by, row_version FROM finance.closing_entry_run WHERE tenant_id = @tenant AND company_id = @company AND (@lid::uuid IS NULL OR ledger_id = @lid) ORDER BY created_at DESC LIMIT @lim", ReadClose, ct, C(SqlParam.Uuid("lid", ledgerId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<ClosingEntryRunDto?> GetClosingRunAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, ledger_id, fiscal_period_id, closing_kind, net_result, status, journal_id, created_by, approved_by, posted_by, row_version FROM finance.closing_entry_run WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadClose, ct, C(new SqlParam("id", id)));

    public Task InsertClosingRunAsync(ClosingEntryRunDto c, decimal net, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.closing_entry_run (tenant_id, company_id, id, ledger_id, fiscal_period_id, closing_kind, net_result, status, created_by) VALUES (@tenant, @company, @id, @lid, @pid, @ck, @net, 'preview', @by)",
            ct, C(new SqlParam("id", c.Id), new SqlParam("lid", c.LedgerId), new SqlParam("pid", c.FiscalPeriodId), new SqlParam("ck", c.ClosingKind), new SqlParam("net", net), new SqlParam("by", c.CreatedBy)));

    public async Task MarkClosingPostedAsync(ClosingEntryRunDto c, Guid journalId, Guid postedBy, Guid? approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.closing_entry_run SET status = 'posted', journal_id = @jid, posted_by = @pb, approved_by = coalesce(@ab, approved_by), row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", c.Id), new SqlParam("ver", c.Version), new SqlParam("jid", journalId), new SqlParam("pb", postedBy), SqlParam.Uuid("ab", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static StatutoryReportRunDto ReadStat(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), (int)r.GetInt64(4), r.GetFieldValue<DateOnly>(5), r.GetFieldValue<DateOnly>(6), r.GetString(7), r.GetString(8), r.GetString(9), r.GetString(10), r.GetGuid(11), r.GetNullableGuid(12), r.GetInt64(13));
    private static ClosingEntryRunDto ReadClose(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetNullableGuid(6), r.GetGuid(7), r.GetNullableGuid(8), r.GetNullableGuid(9), r.GetInt64(10));
}
