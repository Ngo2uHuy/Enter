using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Payables.Contracts;

public sealed class ApPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(ApPermissions.InvoiceView, "AP-01", "Xem hóa đơn mua và công nợ phải trả", false),
        new(ApPermissions.InvoiceCreate, "AP-01", "Tạo hóa đơn nhà cung cấp", false),
        new(ApPermissions.InvoiceEdit, "AP-01", "Sửa hóa đơn NCC nháp", false),
        new(ApPermissions.InvoiceSubmit, "AP-01", "Gửi duyệt hóa đơn NCC", false),
        new(ApPermissions.InvoiceApprove, "AP-01", "Duyệt hóa đơn NCC", true),
        new(ApPermissions.InvoicePost, "AP-01", "Ghi sổ hóa đơn NCC và mở công nợ 331", true),
        new(ApPermissions.InvoiceCancel, "AP-01", "Hủy hóa đơn NCC chưa ghi sổ", false),
        new(ApPermissions.HoldApply, "AP-02", "Áp dụng tạm giữ thanh toán hóa đơn NCC", true),
        new(ApPermissions.HoldRelease, "AP-02", "Gỡ tạm giữ thanh toán hóa đơn NCC", true),
        new(ApPermissions.HoldOverrideApprove, "AP-02", "Duyệt ngoại lệ tạm giữ thanh toán", true),
        new(ApPermissions.PrepaymentView, "AP-03", "Xem trả trước nhà cung cấp", false),
        new(ApPermissions.PrepaymentCreate, "AP-03", "Tạo đề nghị trả trước NCC", false),
        new(ApPermissions.PrepaymentApprove, "AP-03", "Duyệt trả trước NCC", true),
        new(ApPermissions.PrepaymentPost, "AP-03", "Ghi sổ trả trước NCC", true),
        new(ApPermissions.PrepaymentApply, "AP-03", "Bù trừ trả trước vào hóa đơn NCC", true),
        new(ApPermissions.PrepaymentReverse, "AP-03", "Đảo bút toán trả trước NCC", true),
        new(ApPermissions.NoteView, "AP-04", "Xem giấy báo điều chỉnh phải trả", false),
        new(ApPermissions.NoteCreate, "AP-04", "Tạo giấy báo điều chỉnh phải trả", false),
        new(ApPermissions.NoteSubmit, "AP-04", "Gửi duyệt giấy báo điều chỉnh phải trả", false),
        new(ApPermissions.NoteApprove, "AP-04", "Duyệt giấy báo điều chỉnh phải trả", true),
        new(ApPermissions.NotePost, "AP-04", "Ghi sổ giấy báo điều chỉnh phải trả", true),
        new(ApPermissions.AgingView, "AP-05", "Xem tuổi nợ phải trả as-of", false),
        new(ApPermissions.AgingExport, "AP-05", "Xuất báo cáo tuổi nợ phải trả", true),
        new(ApPermissions.StatementReconcile, "AP-05", "Đối chiếu công nợ nhà cung cấp", true),
        new(ApPermissions.AdvanceView, "AP-09", "Xem tạm ứng nhân viên 141", false),
        new(ApPermissions.AdvanceCreate, "AP-09", "Tạo đề nghị tạm ứng nhân viên", false),
        new(ApPermissions.AdvanceApprove, "AP-09", "Duyệt tạm ứng nhân viên độc lập", true),
        new(ApPermissions.AdvancePost, "AP-09", "Ghi sổ tạm ứng nhân viên 141", true),
        new(ApPermissions.ExpenseClaimCreate, "AP-09", "Tạo chứng từ hoàn ứng/công tác phí", false),
        new(ApPermissions.ExpenseClaimSubmit, "AP-09", "Gửi duyệt hoàn ứng", false),
        new(ApPermissions.ExpenseClaimApprove, "AP-09", "Duyệt hoàn ứng độc lập", true),
        new(ApPermissions.ExpenseClaimPost, "AP-09", "Ghi sổ hoàn ứng", true),
        new(ApPermissions.EmployeeAccountView, "AP-09", "Xem số dư tài khoản tạm ứng nhân viên", true),
        new(ApPermissions.InboundInvoiceView, "AP-10", "Xem hóa đơn đầu vào đối chiếu CQT", false),
        new(ApPermissions.InboundInvoiceFetch, "AP-10", "Tải hóa đơn đầu vào từ nguồn đối chiếu", false),
        new(ApPermissions.InboundInvoiceVerify, "AP-10", "Kiểm tra điều kiện khấu trừ hóa đơn đầu vào", true),
        new(ApPermissions.InboundInvoiceAccept, "AP-10", "Xác nhận bằng chứng khấu trừ hóa đơn đầu vào", true),
        new(ApPermissions.InboundInvoiceConfigure, "AP-10", "Cấu hình tham số đối chiếu hóa đơn đầu vào", true),
    ];

    public IEnumerable<SodRule> SodRules => [];
}
