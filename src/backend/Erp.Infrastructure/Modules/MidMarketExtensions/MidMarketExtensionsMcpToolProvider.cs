using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.MidMarketExtensions.Application;

namespace Erp.Infrastructure.Modules.MidMarketExtensions;

public sealed class MidMarketExtensionsMcpToolProvider(MidMarketExtensionsService svc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_config_overrides", McpScopes.ReadEnterprise, "Liệt kê các ghi đè cấu hình theo phạm vi công ty/chi nhánh.", true, true, McpToolArgs.LimitProp),
        new("erp_list_blanket_contracts", McpScopes.ReadEnterprise, "Liệt kê hợp đồng khung mua/bán dài hạn.", true, true, McpToolArgs.LimitProp),
        new("erp_list_close_controls", McpScopes.ReadFinance, "Liệt kê bảng kiểm soát phân bổ & khóa sổ cuối kỳ.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_config_overrides" => new { items = await svc.ListConfigOverridesAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_blanket_contracts" => new { items = await svc.ListBlanketContractsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_close_controls" => new { items = await svc.ListCloseControlsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
