using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.Purchasing.Application;

namespace Erp.Infrastructure.Modules.Purchasing;

public sealed class PurchasingMcpToolProvider(
    PurchaseRequisitionService reqs,
    PurchaseOrderService orders,
    PurchaseInvoiceMatchService matches,
    PurchaseReturnService returns) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_purchase_requisitions", McpScopes.ReadPurchasing, "Liệt kê danh sách đề nghị mua hàng (PR).", true, true, McpToolArgs.LimitProp),
        new("erp_list_purchase_orders", McpScopes.ReadPurchasing, "Liệt kê danh sách đơn mua hàng (PO).", true, true, McpToolArgs.LimitProp),
        new("erp_list_purchase_invoice_matches", McpScopes.ReadPurchasing, "Liệt kê kết quả đối chiếu 3 bên PO / Nhận hàng / Hóa đơn.", true, true, McpToolArgs.LimitProp),
        new("erp_list_purchase_returns", McpScopes.ReadPurchasing, "Liệt kê phiếu hàng mua trả lại NCC.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_purchase_requisitions" => new { items = await reqs.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_purchase_orders" => new { items = await orders.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_purchase_invoice_matches" => new { items = await matches.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_purchase_returns" => new { items = await returns.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
