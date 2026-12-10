using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Purchasing.Contracts;

public sealed class PurchasingPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(PurchasingPermissions.ReqView, "PUR-01", "Xem đề nghị mua hàng", false),
        new(PurchasingPermissions.ReqCreate, "PUR-01", "Tạo đề nghị mua hàng theo cost center", false),
        new(PurchasingPermissions.ReqSubmit, "PUR-01", "Gửi duyệt đề nghị mua hàng", false),
        new(PurchasingPermissions.ReqApprove, "PUR-01", "Duyệt đề nghị mua hàng độc lập", true),
        new(PurchasingPermissions.ReqCancel, "PUR-01", "Hủy đề nghị mua hàng", false),
        new(PurchasingPermissions.OrderView, "PUR-03", "Xem đơn mua hàng", false),
        new(PurchasingPermissions.OrderCreate, "PUR-03", "Tạo đơn mua hàng", false),
        new(PurchasingPermissions.OrderEdit, "PUR-03", "Sửa đơn mua hàng nháp", false),
        new(PurchasingPermissions.OrderSubmit, "PUR-03", "Gửi duyệt đơn mua hàng", false),
        new(PurchasingPermissions.OrderApprove, "PUR-03", "Duyệt đơn mua hàng độc lập", true),
        new(PurchasingPermissions.OrderAmend, "PUR-03", "Sửa đổi đơn mua hàng đã duyệt (tái duyệt)", true),
        new(PurchasingPermissions.OrderCancel, "PUR-03", "Hủy đơn mua hàng", false),
        new(PurchasingPermissions.OrderPrint, "PUR-03", "In đơn mua hàng", false),
        new(PurchasingPermissions.ReceiptView, "PUR-04", "Xem phiếu nhận hàng mua", false),
        new(PurchasingPermissions.ReceiptCreate, "PUR-04", "Tạo phiếu nhận hàng mua (SOD-09)", false),
        new(PurchasingPermissions.ReceiptPost, "PUR-04", "Ghi sổ nhận hàng / GRNI (SOD-09)", true),
        new(PurchasingPermissions.ReceiptReverse, "PUR-04", "Đảo phiếu nhận hàng mua", true),
        new(PurchasingPermissions.InvoiceView, "PUR-05", "Xem kết quả đối chiếu 2/3 chiều hóa đơn mua", false),
        new(PurchasingPermissions.InvoiceMatch, "PUR-05", "Thực hiện đối chiếu 2/3 chiều hóa đơn mua", false),
        new(PurchasingPermissions.InvoiceHold, "PUR-05", "Tạm giữ hóa đơn mua lệch đối chiếu", true),
        new(PurchasingPermissions.InvoiceApproveException, "PUR-05", "Duyệt ngoại lệ đối chiếu hóa đơn mua độc lập", true),
        new(PurchasingPermissions.ReturnView, "PUR-06", "Xem phiếu trả lại hàng mua", false),
        new(PurchasingPermissions.ReturnCreate, "PUR-06", "Tạo phiếu trả lại hàng mua liên kết receipt", false),
        new(PurchasingPermissions.ReturnApprove, "PUR-06", "Duyệt phiếu trả lại hàng mua độc lập", true),
        new(PurchasingPermissions.ReturnPost, "PUR-06", "Ghi sổ xuất trả hàng mua", true),
    ];

    public IEnumerable<SodRule> SodRules => [];
}
