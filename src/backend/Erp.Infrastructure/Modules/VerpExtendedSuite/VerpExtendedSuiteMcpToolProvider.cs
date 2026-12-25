using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.VerpExtendedSuite.Application;

namespace Erp.Infrastructure.Modules.VerpExtendedSuite;

public sealed class VerpExtendedSuiteMcpToolProvider(VerpExtendedSuiteService ext) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_work_steps", McpScopes.ReadManufacturing, "Liệt kê danh mục công đoạn sản xuất và năng suất mục tiêu.", true, true, []),
        new("erp_list_production_plans", McpScopes.ReadManufacturing, "Liệt kê danh sách kế hoạch sản xuất.", true, true, []),
        new("erp_list_production_assignments", McpScopes.ReadManufacturing, "Liệt kê phiếu phân công giao việc sản xuất theo tổ/công đoạn.", true, true, []),
        new("erp_list_outsource_requests", McpScopes.ReadManufacturing, "Liệt kê yêu cầu gia công ngoài.", true, true, []),
        new("erp_list_labor_logs", McpScopes.ReadManufacturing, "Liệt kê nhật ký giờ công nhân công sản xuất.", true, true, []),
        new("erp_list_qms_standards", McpScopes.ReadQms, "Liệt kê danh mục tiêu chuẩn chất lượng & mã lỗi QC.", true, true, []),
        new("erp_list_qms_aql_rules", McpScopes.ReadQms, "Liệt kê bảng quy tắc lấy mẫu AQL ISO 2859-1.", true, true, []),
        new("erp_list_qms_capa", McpScopes.ReadQms, "Liệt kê phiếu hành động khắc phục phòng ngừa (CAPA).", true, true, []),
        new("erp_list_qms_complaints", McpScopes.ReadQms, "Liệt kê danh sách khiếu nại chất lượng khách hàng (QMS).", true, true, []),
        new("erp_list_purchase_suggestions", McpScopes.ReadPurchasing, "Liệt kê danh sách đề xuất mua hàng và trạng thái chuyển PO.", true, true, []),
        new("erp_list_outsource_pos", McpScopes.ReadPurchasing, "Liệt kê đơn đặt hàng gia công ngoài (Outsource PO).", true, true, []),
        new("erp_list_price_tiers", McpScopes.ReadSales, "Liệt kê chính sách chiết khấu bậc giá theo số lượng.", true, true, []),
        new("erp_list_order_completions", McpScopes.ReadSales, "Liệt kê phiếu nghiệm thu hoàn thành đơn hàng.", true, true, []),
        new("erp_list_order_pnl", McpScopes.ReadFinance, "Liệt kê bảng tính lãi lỗ theo đơn hàng (Order P&L).", true, true, []),
        new("erp_list_overhead_allocations", McpScopes.ReadFinance, "Liệt kê bút toán phân bổ chi phí sản xuất chung.", true, true, []),
        new("erp_list_einvoice_providers", McpScopes.ReadTax, "Liệt kê cấu hình kết nối nhà cung cấp hóa đơn điện tử.", true, true, []),
        new("erp_list_gencode_rules", McpScopes.ReadEnterprise, "Liệt kê quy tắc sinh mã chứng từ tự động.", true, true, []),
        new("erp_list_work_calendar", McpScopes.ReadEnterprise, "Liệt kê lịch nghỉ lễ / lịch làm việc công ty.", true, true, []),
        new("erp_list_saved_report_snapshots", McpScopes.ReadAnalytics, "Liệt kê các bản chụp báo cáo định kỳ đã lưu.", true, true, []),
        new("erp_list_import_mappings", McpScopes.ReadEnterprise, "Liệt kê hồ sơ ánh xạ cột import dữ liệu ngoài.", true, true, []),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_work_steps" => new { items = await ext.ListWorkStepsAsync(ct).ConfigureAwait(false) },
        "erp_list_production_plans" => new { items = await ext.ListProductionPlansAsync(ct).ConfigureAwait(false) },
        "erp_list_production_assignments" => new { items = await ext.ListProductionAssignmentsAsync(ct).ConfigureAwait(false) },
        "erp_list_outsource_requests" => new { items = await ext.ListOutsourceRequestsAsync(ct).ConfigureAwait(false) },
        "erp_list_labor_logs" => new { items = await ext.ListLaborLogsAsync(ct).ConfigureAwait(false) },
        "erp_list_qms_standards" => new { items = await ext.ListQualityStandardsAsync(ct).ConfigureAwait(false) },
        "erp_list_qms_aql_rules" => new { items = await ext.ListAqlRulesAsync(ct).ConfigureAwait(false) },
        "erp_list_qms_capa" => new { items = await ext.ListCapaActionsAsync(ct).ConfigureAwait(false) },
        "erp_list_qms_complaints" => new { items = await ext.ListComplaintsAsync(ct).ConfigureAwait(false) },
        "erp_list_purchase_suggestions" => new { items = await ext.ListPurchaseSuggestionsAsync(ct).ConfigureAwait(false) },
        "erp_list_outsource_pos" => new { items = await ext.ListOutsourcePosAsync(ct).ConfigureAwait(false) },
        "erp_list_price_tiers" => new { items = await ext.ListPriceTiersAsync(ct).ConfigureAwait(false) },
        "erp_list_order_completions" => new { items = await ext.ListCompletionVouchersAsync(ct).ConfigureAwait(false) },
        "erp_list_order_pnl" => new { items = await ext.ListOrderPnlsAsync(ct).ConfigureAwait(false) },
        "erp_list_overhead_allocations" => new { items = await ext.ListOverheadAllocationsAsync(ct).ConfigureAwait(false) },
        "erp_list_einvoice_providers" => new { items = await ext.ListEinvoiceProvidersAsync(ct).ConfigureAwait(false) },
        "erp_list_gencode_rules" => new { items = await ext.ListGencodeRulesAsync(ct).ConfigureAwait(false) },
        "erp_list_work_calendar" => new { items = await ext.ListWorkCalendarAsync(ct).ConfigureAwait(false) },
        "erp_list_saved_report_snapshots" => new { items = await ext.ListSavedReportsAsync(ct).ConfigureAwait(false) },
        "erp_list_import_mappings" => new { items = await ext.ListImportMappingsAsync(ct).ConfigureAwait(false) },
        _ => null,
    };
}
