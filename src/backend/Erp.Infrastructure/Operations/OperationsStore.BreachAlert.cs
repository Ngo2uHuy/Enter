using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Operations;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Operations;

public sealed partial class OperationsStore
{
    private const string BrSel = "SELECT id, incident_no, severity, affected_summary, discovered_at, notify_deadline_at, status, recorded_by, approved_by, notified_at, row_version FROM governance.privacy_breach WHERE tenant_id = @tenant ";
    public async Task<IReadOnlyList<PrivacyBreachDto>> ListBreachesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(BrSel + "ORDER BY discovered_at DESC LIMIT @lim", ReadBr, ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<PrivacyBreachDto?> GetBreachAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(BrSel + "AND id = @id", ReadBr, ct, T(new SqlParam("id", id)));
    public Task InsertBreachAsync(PrivacyBreachDto b, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO governance.privacy_breach (tenant_id, id, incident_no, severity, affected_summary, discovered_at, notify_deadline_at, status, recorded_by) VALUES (@tenant, @id, @no, @sv, @sm, @da, @nd, @s, @by)",
            ct, T(new SqlParam("id", b.Id), new SqlParam("no", b.IncidentNo), new SqlParam("sv", b.Severity), new SqlParam("sm", b.AffectedSummary), new SqlParam("da", b.DiscoveredAt, NpgsqlDbType.TimestampTz), new SqlParam("nd", b.NotifyDeadlineAt, NpgsqlDbType.TimestampTz), new SqlParam("s", b.Status), new SqlParam("by", b.RecordedBy)));
    public async Task UpdateBreachAsync(PrivacyBreachDto b, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE governance.privacy_breach SET status = @s, approved_by = @ab, notified_at = @na, row_version = row_version + 1 WHERE tenant_id = @tenant AND id = @id AND row_version = @ver",
            ct, T(new SqlParam("id", b.Id), new SqlParam("ver", b.Version), new SqlParam("s", b.Status), new SqlParam("ab", b.ApprovedBy, NpgsqlDbType.Uuid), new SqlParam("na", b.NotifiedAt, NpgsqlDbType.TimestampTz))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<PrivacyDpaDto>> ListDpasAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, processor_name, role_kind, scope_summary, signed_date, status, row_version FROM governance.privacy_dpa WHERE tenant_id = @tenant ORDER BY signed_date DESC LIMIT @lim",
            r => new PrivacyDpaDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetFieldValue<DateOnly>(4), r.GetString(5), r.GetInt64(6)), ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);

    public async Task<IReadOnlyList<OpsAlertRuleDto>> ListAlertRulesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, metric_key, threshold_text, owner_team, status, row_version FROM platform.ops_alert_rule WHERE tenant_id = @tenant ORDER BY metric_key LIMIT @lim",
            r => new OpsAlertRuleDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt64(5)), ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertAlertRuleAsync(OpsAlertRuleDto r, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.ops_alert_rule (tenant_id, id, metric_key, threshold_text, owner_team, status) VALUES (@tenant, @id, @mk, @th, @ot, @s)",
            ct, T(new SqlParam("id", r.Id), new SqlParam("mk", r.MetricKey), new SqlParam("th", r.ThresholdText), new SqlParam("ot", r.OwnerTeam), new SqlParam("s", r.Status)));

    private static PrivacyBreachDto ReadBr(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetFieldValue<DateTimeOffset>(4), r.GetFieldValue<DateTimeOffset>(5), r.GetString(6), r.GetGuid(7), r.GetNullableGuid(8), r.IsDBNull(9) ? null : r.GetFieldValue<DateTimeOffset>(9), r.GetInt64(10));
}
