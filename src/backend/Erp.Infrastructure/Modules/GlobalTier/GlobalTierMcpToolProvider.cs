using System.Text.Json;
using Erp.Core.Modules.GlobalTier.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.GlobalTier;

public sealed class GlobalTierMcpToolProvider(GlobalTierService svc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_data_residency_policies", McpScopes.ReadEnterprise, "Liệt kê chính sách lưu trữ dữ liệu theo vùng địa lý.", true, true, McpToolArgs.LimitProp),
        new("erp_list_group_restatements", McpScopes.ReadEnterprise, "Liệt kê gói điều chỉnh hồi tố báo cáo tập đoàn.", true, true, McpToolArgs.LimitProp),
        new("erp_list_ai_governance_policies", McpScopes.ReadEnterprise, "Liệt kê chính sách quản trị AI & kiểm soát mô hình.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_data_residency_policies" => new { items = await svc.ListResidencyAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_group_restatements" => new { items = await svc.ListRestatementsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_ai_governance_policies" => new { items = await svc.ListAiPoliciesAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
