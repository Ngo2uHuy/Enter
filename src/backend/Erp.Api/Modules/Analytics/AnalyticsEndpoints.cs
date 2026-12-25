using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Analytics.Application;

namespace Erp.Api.Modules.Analytics;

public sealed record CreateSavedReportRequest(string Code, string Name, string SourceModule, string FilterJson, string AsOfMode, string? ScheduleCron);
public sealed record SaveDashboardConfigRequest(string RoleCode, string Title, string WidgetsJson, int FreshnessSlaSeconds);

[Capability("BIA-01")]
[Capability("BIA-02")]
public static class AnalyticsEndpoints
{
    public static RouteGroupBuilder MapCompanyAnalytics(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/analytics").WithTags("Analytics");
        g.MapGet("/reports", async (AnalyticsService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListReportsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListSavedReports");
        g.MapPost("/reports", async (HttpContext http, AnalyticsService h, CreateSavedReportRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateReportAsync(b.Code, b.Name, b.SourceModule, b.FilterJson, b.AsOfMode, b.ScheduleCron, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateSavedReport").RequireIdempotency("bia.report.create").WithEntityVersion();

        g.MapGet("/dashboards", async (AnalyticsService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListDashboardsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListRoleDashboards");
        g.MapPost("/dashboards", async (HttpContext http, AnalyticsService h, SaveDashboardConfigRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveDashboardAsync(b.RoleCode, b.Title, b.WidgetsJson, b.FreshnessSlaSeconds, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("SaveRoleDashboard").RequireIdempotency("bia.dashboard.save").WithEntityVersion();
        return company;
    }
}
