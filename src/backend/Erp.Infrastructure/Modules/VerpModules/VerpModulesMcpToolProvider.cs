using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.VerpModules.Application;

namespace Erp.Infrastructure.Modules.VerpModules;

public sealed class VerpModulesMcpToolProvider(VerpModulesService svc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_po_assignments", McpScopes.ReadPurchasing, "Liệt kê phiếu giao việc mua hàng & báo giá nhà cung cấp.", true, true, McpToolArgs.PageProps),
        new("erp_list_stock_packages", McpScopes.ReadInventory, "Liệt kê danh sách kiện hàng và vị trí trong kho.", true, true, McpToolArgs.PageProps),
        new("erp_list_production_handovers", McpScopes.ReadManufacturing, "Liệt kê phiếu bàn giao bán thành phẩm giữa các công đoạn.", true, true, McpToolArgs.PageProps),
        new("erp_list_product_cost_calcs", McpScopes.ReadFinance, "Liệt kê bảng tính giá thành sản phẩm (NVL + Nhân công + Chi phí chung).", true, true, McpToolArgs.PageProps),
        new("erp_list_invoice_clearings", McpScopes.ReadFinance, "Liệt kê chứng từ bù trừ công nợ AR ↔ AP.", true, true, McpToolArgs.PageProps),
        new("erp_list_attendance_summaries", McpScopes.ReadHrm, "Liệt kê bảng tổng hợp chấm công tháng.", true, true, McpToolArgs.PageProps),
        new("erp_list_payroll_3p_sheets", McpScopes.ReadPayroll, "Liệt kê bảng kết quả tính lương 3P (P1/P2/P3).", true, true, McpToolArgs.PageProps),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_po_assignments" => await svc.ListPoAssignmentsAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_stock_packages" => await svc.ListPackagesAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_production_handovers" => await svc.ListHandoversAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_product_cost_calcs" => await svc.ListCostCalcsAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_invoice_clearings" => await svc.ListClearingsAsync(McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_attendance_summaries" => await svc.ListAttendanceAsync(McpToolArgs.OptStr(args, "periodYm"), McpToolArgs.Page(args), ct).ConfigureAwait(false),
        "erp_list_payroll_3p_sheets" => await svc.ListF3PAsync(McpToolArgs.OptStr(args, "periodYm"), McpToolArgs.Page(args), ct).ConfigureAwait(false),
        _ => null,
    };
}
