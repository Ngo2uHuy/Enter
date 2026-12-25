using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.ProjectServiceRetail.Application;

namespace Erp.Infrastructure.Modules.ProjectServiceRetail;

public sealed class ProjectServiceRetailMcpToolProvider(ProjectServiceRetailService svc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_projects", McpScopes.ReadProjects, "Liệt kê danh sách dự án & ngân sách dự án.", true, true, McpToolArgs.LimitProp),
        new("erp_list_service_tickets", McpScopes.ReadProjects, "Liệt kê phiếu dịch vụ & bảo hành kỹ thuật.", true, true, McpToolArgs.LimitProp),
        new("erp_list_pos_shifts", McpScopes.ReadProjects, "Liệt kê ca bán lẻ POS và kết ca.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_projects" => new { items = await svc.ListProjectsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_service_tickets" => new { items = await svc.ListTicketsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_pos_shifts" => new { items = await svc.ListShiftsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
