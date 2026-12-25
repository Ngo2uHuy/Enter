using System.Text.Json;
using Erp.Core.Modules.EnterpriseExtensions.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.EnterpriseExtensions;

public sealed class EnterpriseExtensionsMcpToolProvider(EnterpriseExtensionsService svc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_enterprise_ledger_items", McpScopes.ReadEnterprise, "Liệt kê mục sổ cái mở rộng đa chuẩn mực (Multi-GAAP).", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_enterprise_ledger_items" => new { items = await svc.ListLedgerItemsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
