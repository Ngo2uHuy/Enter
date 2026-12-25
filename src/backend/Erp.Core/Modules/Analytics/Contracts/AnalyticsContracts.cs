using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Analytics.Contracts;

public sealed record SavedReportDto(Guid Id, string Code, string Name, string SourceModule, string FilterJson,
    string AsOfMode, string? ScheduleCron, Guid OwnerUserId, string Status, long Version);

public sealed record DashboardConfigDto(Guid Id, string RoleCode, string Title, string WidgetsJson,
    int FreshnessSlaSeconds, string Status, Guid UpdatedBy, DateTimeOffset UpdatedAt, long Version);

public static class AnalyticsPermissions
{
    public static readonly PermissionKey ReportView = new("bia.report.view");
    public static readonly PermissionKey ReportExport = new("bia.report.export");
    public static readonly PermissionKey ReportSchedule = new("bia.report.schedule");
    public static readonly PermissionKey ReportConfigure = new("bia.report.configure");
    public static readonly PermissionKey DashboardView = new("bia.dashboard.view");
    public static readonly PermissionKey DashboardConfigure = new("bia.dashboard.configure");
}

public sealed class AnalyticsPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(AnalyticsPermissions.ReportView, "BIA-01", "Xem báo cáo vận hành as-of theo quyền nguồn", false),
        new(AnalyticsPermissions.ReportExport, "BIA-01", "Xuất báo cáo vận hành theo ACL nguồn", true),
        new(AnalyticsPermissions.ReportSchedule, "BIA-01", "Lập lịch gửi báo cáo vận hành", true),
        new(AnalyticsPermissions.ReportConfigure, "BIA-01", "Cấu hình bộ lọc và mẫu báo cáo vận hành", true),
        new(AnalyticsPermissions.DashboardView, "BIA-02", "Xem dashboard theo vai trò và chỉ báo freshness", false),
        new(AnalyticsPermissions.DashboardConfigure, "BIA-02", "Cấu hình widget dashboard theo vai trò", true),
    ];
    public IEnumerable<SodRule> SodRules => [];
}
