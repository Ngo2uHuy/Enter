using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Receivables.Contracts;

public static class ArPermissions
{
    public static readonly PermissionKey InvoiceView = new("ar.invoice.view");
    public static readonly PermissionKey InvoiceCreate = new("ar.invoice.create");
    public static readonly PermissionKey InvoiceEdit = new("ar.invoice.edit");
    public static readonly PermissionKey InvoiceSubmit = new("ar.invoice.submit");
    public static readonly PermissionKey InvoiceApprove = new("ar.invoice.approve");
    public static readonly PermissionKey InvoicePost = new("ar.invoice.post");
    public static readonly PermissionKey InvoiceCancel = new("ar.invoice.cancel");
    public static readonly PermissionKey InvoiceExport = new("ar.invoice.export");
    public static readonly PermissionKey InvoicePrint = new("ar.invoice.print");
    public static readonly PermissionKey ReceiptView = new("ar.receipt.view");
    public static readonly PermissionKey ReceiptCreate = new("ar.receipt.create");
    public static readonly PermissionKey ReceiptPost = new("ar.receipt.post");
    public static readonly PermissionKey ReceiptAllocate = new("ar.receipt.allocate");
    public static readonly PermissionKey ReceiptUnallocate = new("ar.receipt.unallocate");
    public static readonly PermissionKey ReceiptReverse = new("ar.receipt.reverse");
    public static readonly PermissionKey NoteView = new("ar.note.view");
    public static readonly PermissionKey NoteCreate = new("ar.note.create");
    public static readonly PermissionKey NoteSubmit = new("ar.note.submit");
    public static readonly PermissionKey NoteApprove = new("ar.note.approve");
    public static readonly PermissionKey NotePost = new("ar.note.post");
    public static readonly PermissionKey AgingView = new("ar.aging.view");
    public static readonly PermissionKey AgingExport = new("ar.aging.export");
    public static readonly PermissionKey StatementView = new("ar.statement.view");
    public static readonly PermissionKey StatementSend = new("ar.statement.send");
}

public sealed class ArPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(ArPermissions.InvoiceView, "AR-01", "Xem hóa đơn bán và công nợ phải thu", false),
        new(ArPermissions.InvoiceCreate, "AR-01", "Tạo hóa đơn bán", false),
        new(ArPermissions.InvoiceEdit, "AR-01", "Sửa hóa đơn bán nháp", false),
        new(ArPermissions.InvoiceSubmit, "AR-01", "Gửi duyệt hóa đơn bán", false),
        new(ArPermissions.InvoiceApprove, "AR-01", "Duyệt hóa đơn bán", true),
        new(ArPermissions.InvoicePost, "AR-01", "Ghi sổ hóa đơn bán và mở công nợ 131", true),
        new(ArPermissions.InvoiceCancel, "AR-01", "Hủy hóa đơn bán chưa ghi sổ", false),
        new(ArPermissions.InvoiceExport, "AR-01", "Xuất danh sách hóa đơn bán", true),
        new(ArPermissions.InvoicePrint, "AR-01", "In hóa đơn bán", false),
        new(ArPermissions.ReceiptView, "AR-02", "Xem chứng từ thu tiền khách hàng", false),
        new(ArPermissions.ReceiptCreate, "AR-02", "Tạo phiếu thu tiền khách hàng", false),
        new(ArPermissions.ReceiptPost, "AR-02", "Ghi sổ thu tiền khách hàng", true),
        new(ArPermissions.ReceiptAllocate, "AR-02", "Phân bổ thu tiền vào hóa đơn", true),
        new(ArPermissions.ReceiptUnallocate, "AR-02", "Gỡ phân bổ thu tiền có lý do", true),
        new(ArPermissions.ReceiptReverse, "AR-02", "Đảo chứng từ thu tiền", true),
        new(ArPermissions.NoteView, "AR-03", "Xem giấy báo điều chỉnh phải thu", false),
        new(ArPermissions.NoteCreate, "AR-03", "Tạo giấy báo Có/Nợ phải thu", false),
        new(ArPermissions.NoteSubmit, "AR-03", "Gửi duyệt giấy báo điều chỉnh phải thu", false),
        new(ArPermissions.NoteApprove, "AR-03", "Duyệt giấy báo điều chỉnh phải thu", true),
        new(ArPermissions.NotePost, "AR-03", "Ghi sổ giấy báo điều chỉnh phải thu", true),
        new(ArPermissions.AgingView, "AR-04", "Xem báo cáo tuổi nợ phải thu as-of", false),
        new(ArPermissions.AgingExport, "AR-04", "Xuất báo cáo tuổi nợ phải thu", true),
        new(ArPermissions.StatementView, "AR-04", "Xem bảng đối chiếu công nợ khách hàng", false),
        new(ArPermissions.StatementSend, "AR-04", "Gửi bảng đối chiếu công nợ ra ngoài", true),
    ];

    public IEnumerable<SodRule> SodRules => [new("SOD-02", ArPermissions.InvoicePost, ArPermissions.ReceiptAllocate, SodLevel.Warn)];
}
