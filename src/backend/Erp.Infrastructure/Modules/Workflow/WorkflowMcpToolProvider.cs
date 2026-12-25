using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.Workflow.Application;

namespace Erp.Infrastructure.Modules.Workflow;

public sealed class WorkflowMcpToolProvider(
    ApprovalWorkflowService approvals,
    ApprovalPolicyAdministration policies,
    ApprovalDelegationAdministration delegations) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_approval_requests", McpScopes.ReadWorkflow, "Liệt kê các yêu cầu phê duyệt trong hộp duyệt (lọc tùy chọn theo trạng thái).", true, true,
        [
            new("state", "string", "Trạng thái cần lọc: pending, approved, rejected (tùy chọn).", false),
            new("limit", "integer", "Số bản ghi tối đa (1–200).", false),
        ]),
        new("erp_list_approval_policies", McpScopes.ReadWorkflow, "Liệt kê cấu hình chính sách ngưỡng phê duyệt N0/N1/N2.", true, true, McpToolArgs.LimitProp),
        new("erp_list_approval_delegations", McpScopes.ReadWorkflow, "Liệt kê danh sách ủy quyền phê duyệt có thời hạn.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_approval_requests" => new { items = await approvals.ListAsync(McpToolArgs.OptStr(args, "state"), null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_approval_policies" => new { items = await policies.ListAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_approval_delegations" => new { items = await delegations.ListAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
