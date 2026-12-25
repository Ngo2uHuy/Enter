using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.VerpWave2Inventory.Application;

namespace Erp.Infrastructure.Modules.VerpWave2Inventory;

public sealed class VerpWave2InventoryMcpToolProvider(VerpWave2InventoryService inv) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_boms", McpScopes.ReadInventory, "Liệt kê danh sách định mức nguyên vật liệu (BOM) nhiều cấp.", true, true, McpToolArgs.PageProps),
        new("erp_explode_bom", McpScopes.ReadInventory, "Bùng nổ định mức nguyên vật liệu (BOM explosion) theo mã thành phẩm và số lượng mục tiêu.", true, true,
        [
            new("rootItemCode", "string", "Mã thành phẩm/bán thành phẩm gốc.", true),
            new("targetQty", "string", "Số lượng mục tiêu dạng chuỗi thập phân (VD: '100').", true),
        ]),
        new("erp_list_stock_requirements", McpScopes.ReadInventory, "Liệt kê các phiếu yêu cầu xuất/cấp vật tư kho.", true, true, McpToolArgs.PageProps),
        new("erp_list_warehouse_zone_bins", McpScopes.ReadInventory, "Liệt kê sơ đồ vị trí khu/dãy/kệ/ô trong kho.", true, true, McpToolArgs.PageProps),
        new("erp_list_stock_takes", McpScopes.ReadInventory, "Liệt kê các kỳ kiểm kê kho và trạng thái xác nhận kế toán.", true, true, McpToolArgs.PageProps),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_boms" => await inv.ListBomsAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_explode_bom" => new { items = await inv.ExplodeBomAsync(McpToolArgs.ReqStr(args, "rootItemCode"), McpToolArgs.ReqStr(args, "targetQty"), ct).ConfigureAwait(false) },
        "erp_list_stock_requirements" => await inv.ListStockRequirementsAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_warehouse_zone_bins" => await inv.ListZoneBinsAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_stock_takes" => await inv.ListStockTakesAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        _ => null,
    };
}
