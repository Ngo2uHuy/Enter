using System.Text.Json;
using Erp.Core.Modules.Inventory.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.Inventory;

public sealed class InventoryMcpToolProvider(
    InventoryStockService stock,
    InventoryAdjustmentService adjustments,
    InventoryTransferDocService transfers,
    InventoryCostingService costing) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_stock_balances", McpScopes.ReadInventory, "Liệt kê số dư tồn kho hiện tại theo kho và mặt hàng.", true, true,
        [
            new("warehouseId", "string", "UUID kho cần lọc (tùy chọn).", false),
            new("limit", "integer", "Số bản ghi tối đa (1–200).", false),
        ]),
        new("erp_list_stock_movements", McpScopes.ReadInventory, "Liệt kê thẻ kho / lịch sử nhập xuất tồn kho.", true, true,
        [
            new("warehouseId", "string", "UUID kho cần lọc (tùy chọn).", false),
            new("itemId", "string", "UUID mặt hàng cần lọc (tùy chọn).", false),
            new("limit", "integer", "Số bản ghi tối đa (1–200).", false),
        ]),
        new("erp_list_stock_adjustments", McpScopes.ReadInventory, "Liệt kê phiếu điều chỉnh tồn kho.", true, true, McpToolArgs.LimitProp),
        new("erp_list_stock_transfers", McpScopes.ReadInventory, "Liệt kê phiếu điều chuyển nội bộ giữa các kho.", true, true, McpToolArgs.LimitProp),
        new("erp_list_inventory_cost_runs", McpScopes.ReadInventory, "Liệt kê các đợt tính giá vốn xuất kho.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_stock_balances" => new { items = await stock.ListBalancesAsync(McpToolArgs.OptGuid(args, "warehouseId"), McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_stock_movements" => new { items = await stock.ListMovementsAsync(McpToolArgs.OptGuid(args, "warehouseId"), McpToolArgs.OptGuid(args, "itemId"), McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_stock_adjustments" => new { items = await adjustments.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_stock_transfers" => new { items = await transfers.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_inventory_cost_runs" => new { items = await costing.ListRunsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
