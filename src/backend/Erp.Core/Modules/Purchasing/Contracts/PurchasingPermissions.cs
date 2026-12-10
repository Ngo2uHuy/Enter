using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Purchasing.Contracts;

public static class PurchasingPermissions
{
    public static readonly PermissionKey ReqView = new("pur.requisition.view");
    public static readonly PermissionKey ReqCreate = new("pur.requisition.create");
    public static readonly PermissionKey ReqSubmit = new("pur.requisition.submit");
    public static readonly PermissionKey ReqApprove = new("pur.requisition.approve");
    public static readonly PermissionKey ReqCancel = new("pur.requisition.cancel");

    public static readonly PermissionKey OrderView = new("pur.order.view");
    public static readonly PermissionKey OrderCreate = new("pur.order.create");
    public static readonly PermissionKey OrderEdit = new("pur.order.edit");
    public static readonly PermissionKey OrderSubmit = new("pur.order.submit");
    public static readonly PermissionKey OrderApprove = new("pur.order.approve");
    public static readonly PermissionKey OrderAmend = new("pur.order.amend");
    public static readonly PermissionKey OrderCancel = new("pur.order.cancel");
    public static readonly PermissionKey OrderPrint = new("pur.order.print");

    public static readonly PermissionKey ReceiptView = new("pur.receipt.view");
    public static readonly PermissionKey ReceiptCreate = new("pur.receipt.create");
    public static readonly PermissionKey ReceiptPost = new("pur.receipt.post");
    public static readonly PermissionKey ReceiptReverse = new("pur.receipt.reverse");

    public static readonly PermissionKey InvoiceView = new("pur.invoice.view");
    public static readonly PermissionKey InvoiceMatch = new("pur.invoice.match");
    public static readonly PermissionKey InvoiceHold = new("pur.invoice.hold");
    public static readonly PermissionKey InvoiceApproveException = new("pur.invoice.approve_exception");

    public static readonly PermissionKey ReturnView = new("pur.return.view");
    public static readonly PermissionKey ReturnCreate = new("pur.return.create");
    public static readonly PermissionKey ReturnApprove = new("pur.return.approve");
    public static readonly PermissionKey ReturnPost = new("pur.return.post");
}
