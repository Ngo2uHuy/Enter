using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Sales.Contracts;

public static class SalesPermissions
{
    public static readonly PermissionKey QuoteView = new("sal.quote.view");
    public static readonly PermissionKey QuoteCreate = new("sal.quote.create");
    public static readonly PermissionKey QuoteEdit = new("sal.quote.edit");
    public static readonly PermissionKey QuoteSubmit = new("sal.quote.submit");
    public static readonly PermissionKey QuoteApprove = new("sal.quote.approve");
    public static readonly PermissionKey QuoteCancel = new("sal.quote.cancel");
    public static readonly PermissionKey QuotePrint = new("sal.quote.print");

    public static readonly PermissionKey OrderView = new("sal.order.view");
    public static readonly PermissionKey OrderCreate = new("sal.order.create");
    public static readonly PermissionKey OrderEdit = new("sal.order.edit");
    public static readonly PermissionKey OrderSubmit = new("sal.order.submit");
    public static readonly PermissionKey OrderApprove = new("sal.order.approve");
    public static readonly PermissionKey OrderCancel = new("sal.order.cancel");
    public static readonly PermissionKey OrderAmend = new("sal.order.amend");

    public static readonly PermissionKey PriceListView = new("sal.price_list.view");
    public static readonly PermissionKey PriceListConfigure = new("sal.price_list.configure");
    public static readonly PermissionKey PriceListApprove = new("sal.price_list.approve");
    public static readonly PermissionKey DiscountOverride = new("sal.discount.override");

    public static readonly PermissionKey CreditCheckView = new("sal.credit_check.view");
    public static readonly PermissionKey CreditHoldOverride = new("sal.credit_hold.override");
    public static readonly PermissionKey CreditHoldRelease = new("sal.credit_hold.release");

    public static readonly PermissionKey ReservationView = new("sal.reservation.view");
    public static readonly PermissionKey ReservationCreate = new("sal.reservation.create");
    public static readonly PermissionKey ReservationRelease = new("sal.reservation.release");
    public static readonly PermissionKey DeliveryView = new("sal.delivery.view");
    public static readonly PermissionKey DeliveryCreate = new("sal.delivery.create");
    public static readonly PermissionKey DeliveryPost = new("sal.delivery.post");
    public static readonly PermissionKey BackorderView = new("sal.backorder.view");

    public static readonly PermissionKey InvoiceReqCreate = new("sal.invoice_request.create");
    public static readonly PermissionKey InvoiceReqView = new("sal.invoice_request.view");
    public static readonly PermissionKey InvoiceReqCancel = new("sal.invoice_request.cancel");

    public static readonly PermissionKey ReturnView = new("sal.return.view");
    public static readonly PermissionKey ReturnCreate = new("sal.return.create");
    public static readonly PermissionKey ReturnSubmit = new("sal.return.submit");
    public static readonly PermissionKey ReturnApprove = new("sal.return.approve");
    public static readonly PermissionKey ReturnPost = new("sal.return.post");
    public static readonly PermissionKey CreditNoteRequest = new("sal.credit_note.request");
}
