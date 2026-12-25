using System.Text.Json;
using Erp.Core.Modules.EnterpriseGroup.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.EnterpriseGroup;

public sealed class EnterpriseGroupMcpToolProvider(EnterpriseGroupService svc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_intercompany_transactions", McpScopes.ReadEnterprise, "Liệt kê giao dịch liên công ty (Intercompany) trong tập đoàn.", true, true, McpToolArgs.LimitProp),
        new("erp_list_consolidation_packages", McpScopes.ReadEnterprise, "Liệt kê gói dữ liệu hợp nhất báo cáo tài chính tập đoàn.", true, true, McpToolArgs.LimitProp),
        new("erp_list_epm_scenarios", McpScopes.ReadEnterprise, "Liệt kê kịch bản lập kế hoạch & dự báo tài chính (EPM).", true, true, McpToolArgs.LimitProp),
        new("erp_list_grc_risk_controls", McpScopes.ReadEnterprise, "Liệt kê danh mục rủi ro và kiểm soát nội bộ (GRC).", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_intercompany_transactions" => new { items = await svc.ListIcAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_consolidation_packages" => new { items = await svc.ListPackagesAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_epm_scenarios" => new { items = await svc.ListScenariosAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_grc_risk_controls" => new { items = await svc.ListRiskControlsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
