using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Sales.Contracts;

public sealed class SalesPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(SalesPermissions.QuoteView, "SAL-01", "Xem báo giá bán hàng", false),
        new(SalesPermissions.QuoteCreate, "SAL-01", "Tạo báo giá bán hàng", false),
        new(SalesPermissions.QuoteEdit, "SAL-01", "Sửa báo giá nháp", false),
        new(SalesPermissions.QuoteSubmit, "SAL-01", "Gửi duyệt báo giá", false),
        new(SalesPermissions.QuoteApprove, "SAL-01", "Duyệt báo giá độc lập", true),
        new(SalesPermissions.QuoteCancel, "SAL-01", "Hủy báo giá", false),
        new(SalesPermissions.QuotePrint, "SAL-01", "In báo giá", false),
        new(SalesPermissions.OrderView, "SAL-02", "Xem đơn bán hàng", false),
        new(SalesPermissions.OrderCreate, "SAL-02", "Tạo đơn bán hàng", false),
        new(SalesPermissions.OrderEdit, "SAL-02", "Sửa đơn bán hàng nháp", false),
        new(SalesPermissions.OrderSubmit, "SAL-02", "Gửi duyệt đơn bán hàng", false),
        new(SalesPermissions.OrderApprove, "SAL-02", "Duyệt đơn bán hàng độc lập", true),
        new(SalesPermissions.OrderCancel, "SAL-02", "Hủy đơn bán hàng", false),
        new(SalesPermissions.OrderAmend, "SAL-02", "Sửa đổi đơn bán hàng đã duyệt (tái duyệt)", true),
        new(SalesPermissions.PriceListView, "SAL-03", "Xem bảng giá và giới hạn chiết khấu", false),
        new(SalesPermissions.PriceListConfigure, "SAL-03", "Cấu hình bảng giá hiệu lực", true),
        new(SalesPermissions.PriceListApprove, "SAL-03", "Duyệt bảng giá độc lập", true),
        new(SalesPermissions.DiscountOverride, "SAL-03", "Vượt trần chiết khấu có lý do", true),
        new(SalesPermissions.CreditCheckView, "SAL-04", "Xem kiểm tra hạn mức tín dụng khách hàng", false),
        new(SalesPermissions.CreditHoldOverride, "SAL-04", "Duyệt ngoại lệ vượt hạn mức tín dụng độc lập", true),
        new(SalesPermissions.CreditHoldRelease, "SAL-04", "Gỡ tạm giữ tín dụng đơn hàng", true),
        new(SalesPermissions.ReservationView, "SAL-05", "Xem giữ hàng bán", false),
        new(SalesPermissions.ReservationCreate, "SAL-05", "Giữ hàng cho đơn bán", false),
        new(SalesPermissions.ReservationRelease, "SAL-05", "Giải phóng giữ hàng bán", false),
        new(SalesPermissions.DeliveryView, "SAL-05", "Xem phiếu giao hàng bán", false),
        new(SalesPermissions.DeliveryCreate, "SAL-05", "Tạo phiếu giao hàng bán", false),
        new(SalesPermissions.DeliveryPost, "SAL-05", "Ghi sổ xuất giao hàng / 157", true),
        new(SalesPermissions.BackorderView, "SAL-05", "Xem danh sách backorder còn giao", false),
        new(SalesPermissions.InvoiceReqCreate, "SAL-06", "Tạo yêu cầu xuất hóa đơn bán idempotent", false),
        new(SalesPermissions.InvoiceReqView, "SAL-06", "Xem yêu cầu xuất hóa đơn bán", false),
        new(SalesPermissions.InvoiceReqCancel, "SAL-06", "Hủy yêu cầu xuất hóa đơn chưa phát hành", false),
        new(SalesPermissions.ReturnView, "SAL-07", "Xem đơn trả hàng bán (RMA)", false),
        new(SalesPermissions.ReturnCreate, "SAL-07", "Tạo đơn trả hàng bán (RMA)", false),
        new(SalesPermissions.ReturnSubmit, "SAL-07", "Gửi duyệt trả hàng bán", false),
        new(SalesPermissions.ReturnApprove, "SAL-07", "Duyệt trả hàng bán độc lập", true),
        new(SalesPermissions.ReturnPost, "SAL-07", "Ghi sổ nhập lại hàng bán bị trả lại", true),
        new(SalesPermissions.CreditNoteRequest, "SAL-07", "Đề nghị giấy báo Có (AR-03) cho hàng trả lại", false),
    ];

    public IEnumerable<SodRule> SodRules => [];
}
