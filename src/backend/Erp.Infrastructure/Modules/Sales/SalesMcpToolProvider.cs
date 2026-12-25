using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.Sales.Application;

namespace Erp.Infrastructure.Modules.Sales;

public sealed class SalesMcpToolProvider(
    SalesQuoteService quotes,
    SalesOrderService orders,
    SalesDeliveryService deliveries,
    SalesReturnService returns,
    SalesPriceListService priceLists,
    SalesCreditService credits,
    SalesInvoiceRequestService invoiceReqs) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_sales_quotes", McpScopes.ReadSales, "Liệt kê danh sách báo giá bán hàng.", true, true, McpToolArgs.LimitProp),
        new("erp_list_sales_orders", McpScopes.ReadSales, "Liệt kê danh sách đơn bán hàng (SO).", true, true, McpToolArgs.LimitProp),
        new("erp_list_sales_deliveries", McpScopes.ReadSales, "Liệt kê phiếu giao hàng bán.", true, true, McpToolArgs.LimitProp),
        new("erp_list_sales_returns", McpScopes.ReadSales, "Liệt kê phiếu hàng bán trả lại.", true, true, McpToolArgs.LimitProp),
        new("erp_list_sales_price_lists", McpScopes.ReadSales, "Liệt kê bảng giá bán hàng.", true, true, McpToolArgs.LimitProp),
        new("erp_list_sales_credit_checks", McpScopes.ReadSales, "Liệt kê kết quả kiểm tra hạn mức tín dụng khách hàng.", true, true, McpToolArgs.LimitProp),
        new("erp_list_sales_invoice_requests", McpScopes.ReadSales, "Liệt kê yêu cầu xuất hóa đơn bán hàng.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_sales_quotes" => new { items = await quotes.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_sales_orders" => new { items = await orders.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_sales_deliveries" => new { items = await deliveries.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_sales_returns" => new { items = await returns.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_sales_price_lists" => new { items = await priceLists.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_sales_credit_checks" => new { items = await credits.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_sales_invoice_requests" => new { items = await invoiceReqs.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
