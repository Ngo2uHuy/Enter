using System.Text.Json;
using Erp.Core.Modules.Analytics.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.Analytics;

public sealed class AnalyticsMcpToolProvider(AnalyticsService analytics) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_bi_reports", McpScopes.ReadAnalytics, "Liệt kê danh mục báo cáo vận hành BI đã lưu.", true, true, McpToolArgs.LimitProp),
        new("erp_list_bi_dashboards", McpScopes.ReadAnalytics, "Liệt kê cấu hình bảng điều khiển (Dashboard) BI.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_bi_reports" => new { items = await analytics.ListReportsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_bi_dashboards" => new { items = await analytics.ListDashboardsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
