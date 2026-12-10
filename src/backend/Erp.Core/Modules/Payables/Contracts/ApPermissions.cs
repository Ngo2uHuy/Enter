using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Payables.Contracts;

public static class ApPermissions
{
    public static readonly PermissionKey InvoiceView = new("ap.invoice.view");
    public static readonly PermissionKey InvoiceCreate = new("ap.invoice.create");
    public static readonly PermissionKey InvoiceEdit = new("ap.invoice.edit");
    public static readonly PermissionKey InvoiceSubmit = new("ap.invoice.submit");
    public static readonly PermissionKey InvoiceApprove = new("ap.invoice.approve");
    public static readonly PermissionKey InvoicePost = new("ap.invoice.post");
    public static readonly PermissionKey InvoiceCancel = new("ap.invoice.cancel");
    public static readonly PermissionKey HoldApply = new("ap.hold.apply");
    public static readonly PermissionKey HoldRelease = new("ap.hold.release");
    public static readonly PermissionKey HoldOverrideApprove = new("ap.hold.override_approve");
    public static readonly PermissionKey PrepaymentView = new("ap.prepayment.view");
    public static readonly PermissionKey PrepaymentCreate = new("ap.prepayment.create");
    public static readonly PermissionKey PrepaymentApprove = new("ap.prepayment.approve");
    public static readonly PermissionKey PrepaymentPost = new("ap.prepayment.post");
    public static readonly PermissionKey PrepaymentApply = new("ap.prepayment.apply");
    public static readonly PermissionKey PrepaymentReverse = new("ap.prepayment.reverse");
    public static readonly PermissionKey NoteView = new("ap.note.view");
    public static readonly PermissionKey NoteCreate = new("ap.note.create");
    public static readonly PermissionKey NoteSubmit = new("ap.note.submit");
    public static readonly PermissionKey NoteApprove = new("ap.note.approve");
    public static readonly PermissionKey NotePost = new("ap.note.post");
    public static readonly PermissionKey AgingView = new("ap.aging.view");
    public static readonly PermissionKey AgingExport = new("ap.aging.export");
    public static readonly PermissionKey StatementReconcile = new("ap.statement.reconcile");
    public static readonly PermissionKey AdvanceView = new("ap.advance.view");
    public static readonly PermissionKey AdvanceCreate = new("ap.advance.create");
    public static readonly PermissionKey AdvanceApprove = new("ap.advance.approve");
    public static readonly PermissionKey AdvancePost = new("ap.advance.post");
    public static readonly PermissionKey ExpenseClaimCreate = new("ap.expense_claim.create");
    public static readonly PermissionKey ExpenseClaimSubmit = new("ap.expense_claim.submit");
    public static readonly PermissionKey ExpenseClaimApprove = new("ap.expense_claim.approve");
    public static readonly PermissionKey ExpenseClaimPost = new("ap.expense_claim.post");
    public static readonly PermissionKey EmployeeAccountView = new("ap.employee_account.view");
    public static readonly PermissionKey InboundInvoiceView = new("ap.inbound_invoice.view");
    public static readonly PermissionKey InboundInvoiceFetch = new("ap.inbound_invoice.fetch");
    public static readonly PermissionKey InboundInvoiceVerify = new("ap.inbound_invoice.verify");
    public static readonly PermissionKey InboundInvoiceAccept = new("ap.inbound_invoice.accept");
    public static readonly PermissionKey InboundInvoiceConfigure = new("ap.inbound_invoice.configure");
}
