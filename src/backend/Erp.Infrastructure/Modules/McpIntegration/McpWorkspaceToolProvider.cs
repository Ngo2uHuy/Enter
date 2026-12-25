using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.McpIntegration;

public sealed class McpWorkspaceToolProvider(McpIntegrationService mcp) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_get_company_overview", McpScopes.ReadWorkspace, "Lấy thông tin tổng quan công ty hiện tại, tiền tệ hạch toán và danh sách chi nhánh.", true, true, []),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement arguments, CancellationToken ct)
        => toolName == "erp_get_company_overview"
            ? await mcp.GetCompanyOverviewAsync(ct).ConfigureAwait(false)
            : null;
}
