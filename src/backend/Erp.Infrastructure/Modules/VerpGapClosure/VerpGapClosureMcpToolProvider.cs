using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.VerpGapClosure.Application;

namespace Erp.Infrastructure.Modules.VerpGapClosure;

public sealed class VerpGapClosureMcpToolProvider(VerpGapClosureService svc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_production_molds", McpScopes.ReadManufacturing, "Liệt kê danh mục khuôn mẫu sản xuất và cảnh báo số lượt dập/bảo trì.", true, true, []),
        new("erp_list_product_semis", McpScopes.ReadManufacturing, "Liệt kê danh mục bán thành phẩm theo công đoạn và tỷ lệ hao hụt.", true, true, []),
        new("erp_list_month_plans", McpScopes.ReadManufacturing, "Liệt kê kế hoạch sản xuất theo tháng.", true, true, []),
        new("erp_list_production_turn_shifts", McpScopes.ReadManufacturing, "Liệt kê lịch xoay ca / phân bổ ca sản xuất theo dây chuyền.", true, true, []),
        new("erp_list_outsource_tracks", McpScopes.ReadManufacturing, "Liệt kê bảng theo dõi xuất vật tư & nhận thành phẩm gia công ngoài.", true, true, []),
        new("erp_list_purity_calcs", McpScopes.ReadInventory, "Liệt kê bảng tính hàm lượng / độ tinh khiết quy đổi nguyên vật liệu.", true, true, []),
        new("erp_list_product_properties", McpScopes.ReadInventory, "Liệt kê danh mục thuộc tính kỹ thuật hàng hóa.", true, true, []),
        new("erp_list_inventory_rotations", McpScopes.ReadInventory, "Liệt kê chỉ số vòng quay tồn kho và số ngày tồn kho (DOH).", true, true, []),
        new("erp_list_material_calcs", McpScopes.ReadPurchasing, "Liệt kê bảng tính nhu cầu mua vật tư ròng (MRP Material Calc).", true, true, []),
        new("erp_list_supplier_price_lists", McpScopes.ReadPurchasing, "Liệt kê bảng giá chào hàng của nhà cung cấp theo hiệu lực.", true, true, []),
        new("erp_list_timekeeping_symbols", McpScopes.ReadHrm, "Liệt kê danh mục ký hiệu chấm công và ký hiệu nghỉ phép.", true, true, []),
        new("erp_list_department_calendars", McpScopes.ReadHrm, "Liệt kê lịch làm việc và nghỉ bù theo phòng ban.", true, true, []),
        new("erp_list_barcode_configs", McpScopes.ReadEnterprise, "Liệt kê cấu hình chuẩn mã vạch / QR Code.", true, true, []),
        new("erp_list_user_notifications", McpScopes.ReadWorkspace, "Liệt kê thông báo nội bộ hệ thống.", true, true, []),
        new("erp_list_user_guides", McpScopes.ReadWorkspace, "Liệt kê kho hướng dẫn sử dụng / SOP nội bộ theo phân hệ.", true, true, []),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_production_molds" => new { items = await svc.ListMoldsAsync(ct).ConfigureAwait(false) },
        "erp_list_product_semis" => new { items = await svc.ListSemisAsync(ct).ConfigureAwait(false) },
        "erp_list_month_plans" => new { items = await svc.ListMonthPlansAsync(ct).ConfigureAwait(false) },
        "erp_list_production_turn_shifts" => new { items = await svc.ListTurnShiftsAsync(ct).ConfigureAwait(false) },
        "erp_list_outsource_tracks" => new { items = await svc.ListOutsourceTracksAsync(ct).ConfigureAwait(false) },
        "erp_list_purity_calcs" => new { items = await svc.ListPurityCalcsAsync(ct).ConfigureAwait(false) },
        "erp_list_product_properties" => new { items = await svc.ListPropertiesAsync(ct).ConfigureAwait(false) },
        "erp_list_inventory_rotations" => new { items = await svc.ListRotationsAsync(ct).ConfigureAwait(false) },
        "erp_list_material_calcs" => new { items = await svc.ListMaterialCalcsAsync(ct).ConfigureAwait(false) },
        "erp_list_supplier_price_lists" => new { items = await svc.ListSupplierPricesAsync(ct).ConfigureAwait(false) },
        "erp_list_timekeeping_symbols" => new { items = await svc.ListSymbolsAsync(ct).ConfigureAwait(false) },
        "erp_list_department_calendars" => new { items = await svc.ListDeptCalendarsAsync(ct).ConfigureAwait(false) },
        "erp_list_barcode_configs" => new { items = await svc.ListBarcodeConfigsAsync(ct).ConfigureAwait(false) },
        "erp_list_user_notifications" => new { items = await svc.ListNotificationsAsync(ct).ConfigureAwait(false) },
        "erp_list_user_guides" => new { items = await svc.ListGuidesAsync(ct).ConfigureAwait(false) },
        _ => null,
    };
}
