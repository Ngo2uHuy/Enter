using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.VerpPractices.Application;

namespace Erp.Infrastructure.Modules.VerpPractices;

public sealed class VerpPracticesMcpToolProvider(VerpPracticesService svc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_material_reservations", McpScopes.ReadInventory, "Liệt kê phiếu giữ hàng & phân bổ tồn kho ưu tiên.", true, true, McpToolArgs.PageProps),
        new("erp_list_substitute_items", McpScopes.ReadInventory, "Liệt kê danh mục vật tư thay thế và tỷ lệ quy đổi.", true, true, McpToolArgs.PageProps),
        new("erp_list_material_snapshots", McpScopes.ReadManufacturing, "Liệt kê lịch sử chốt tiêu hao nguyên vật liệu theo LSX.", true, true, McpToolArgs.PageProps),
        new("erp_list_qc_batches", McpScopes.ReadQms, "Liệt kê các lô kiểm tra chất lượng (QC Batch).", true, true, McpToolArgs.PageProps),
        new("erp_list_order_priority_progress", McpScopes.ReadSales, "Liệt kê tiến độ thực hiện và mức ưu tiên đơn bán hàng.", true, true, McpToolArgs.PageProps),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_material_reservations" => await svc.ListReservationsAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_substitute_items" => await svc.ListSubstitutesAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_material_snapshots" => await svc.ListSnapshotsAsync(McpToolArgs.OptStr(args, "productionOrderNo"), McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_qc_batches" => await svc.ListQcBatchesAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_order_priority_progress" => await svc.ListOrderProgressAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        _ => null,
    };
}
