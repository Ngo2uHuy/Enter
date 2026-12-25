using System.Data.Common;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Analytics.Application;
using Erp.Core.Modules.Analytics.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Analytics;

public sealed class AnalyticsStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IAnalyticsStore
{
    public async Task<IReadOnlyList<SavedReportDto>> ListReportsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,code,name,source_module,filter_json::text,as_of_mode,schedule_cron,owner_user_id,status,row_version FROM analytics.saved_report WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadRep, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertReportAsync(SavedReportDto r, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO analytics.saved_report (tenant_id,company_id,id,code,name,source_module,filter_json,as_of_mode,schedule_cron,owner_user_id,status) VALUES (@tenant,@company,@id,@code,@name,@mod,@fj::jsonb,@mode,@cron,@own,@st)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("code", r.Code), new SqlParam("name", r.Name), new SqlParam("mod", r.SourceModule), new SqlParam("fj", r.FilterJson), new SqlParam("mode", r.AsOfMode), SqlParam.Text("cron", r.ScheduleCron), new SqlParam("own", r.OwnerUserId), new SqlParam("st", r.Status)));

    public async Task<IReadOnlyList<DashboardConfigDto>> ListDashboardsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,role_code,title,widgets_json::text,freshness_sla_seconds,status,updated_by,updated_at,row_version FROM analytics.dashboard_config WHERE tenant_id=@tenant AND company_id=@company ORDER BY updated_at DESC LIMIT @lim",
            ReadDash, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task UpsertDashboardAsync(DashboardConfigDto d, CancellationToken ct)
        => db.ExecuteAsync("""
            INSERT INTO analytics.dashboard_config (tenant_id,company_id,id,role_code,title,widgets_json,freshness_sla_seconds,status,updated_by,updated_at)
            VALUES (@tenant,@company,@id,@rc,@title,@wj::jsonb,@sla,@st,@by,@at)
            ON CONFLICT (tenant_id,company_id,role_code) DO UPDATE
            SET title=EXCLUDED.title,widgets_json=EXCLUDED.widgets_json,freshness_sla_seconds=EXCLUDED.freshness_sla_seconds,status=EXCLUDED.status,updated_by=EXCLUDED.updated_by,updated_at=EXCLUDED.updated_at,row_version=analytics.dashboard_config.row_version+1
            """, ct, C(new SqlParam("id", d.Id), new SqlParam("rc", d.RoleCode), new SqlParam("title", d.Title), new SqlParam("wj", d.WidgetsJson), new SqlParam("sla", d.FreshnessSlaSeconds), new SqlParam("st", d.Status), new SqlParam("by", d.UpdatedBy), new SqlParam("at", d.UpdatedAt, NpgsqlDbType.TimestampTz)));

    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static SavedReportDto ReadRep(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.IsDBNull(6) ? null : r.GetString(6), r.GetGuid(7), r.GetString(8), r.GetInt64(9));
    private static DashboardConfigDto ReadDash(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetString(5), r.GetGuid(6), r.GetFieldValue<DateTimeOffset>(7), r.GetInt64(8));
}

public static class AnalyticsInfrastructureModule
{
    public static IServiceCollection AddAnalyticsModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, AnalyticsPermissionModule>();
        services.AddScoped<IAnalyticsStore, AnalyticsStore>();
        services.AddScoped<AnalyticsService>();
        return services;
    }
}
