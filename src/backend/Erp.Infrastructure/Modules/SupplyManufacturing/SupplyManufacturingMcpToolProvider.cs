using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.SupplyManufacturing.Application;

namespace Erp.Infrastructure.Modules.SupplyManufacturing;

public sealed class SupplyManufacturingMcpToolProvider(SupplyManufacturingService svc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_production_orders", McpScopes.ReadManufacturing, "Liệt kê danh sách lệnh sản xuất (LSX).", true, true, McpToolArgs.LimitProp),
        new("erp_list_scm_shipments", McpScopes.ReadPurchasing, "Liệt kê vận đơn và lịch giao vận SCM.", true, true, McpToolArgs.LimitProp),
        new("erp_list_wms_bins", McpScopes.ReadInventory, "Liệt kê danh sách vị trí ô kệ kho (WMS Bins).", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_production_orders" => new { items = await svc.ListProductionOrdersAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_scm_shipments" => new { items = await svc.ListShipmentsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_wms_bins" => new { items = await svc.ListBinsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
