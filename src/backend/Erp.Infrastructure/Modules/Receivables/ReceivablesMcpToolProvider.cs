using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.Receivables.Application;

namespace Erp.Infrastructure.Modules.Receivables;

public sealed class ReceivablesMcpToolProvider(
    ArService ar,
    ArNotesAndAgingService notes) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_ar_invoices", McpScopes.ReadReceivables, "Liệt kê hóa đơn phải thu khách hàng (AR).", true, true, McpToolArgs.LimitProp),
        new("erp_list_ar_receipts", McpScopes.ReadReceivables, "Liệt kê phiếu thu tiền khách hàng (AR).", true, true, McpToolArgs.LimitProp),
        new("erp_list_ar_notes", McpScopes.ReadReceivables, "Liệt kê giấy báo Nợ / Có công nợ phải thu.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_ar_invoices" => new { items = await ar.ListInvoicesAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_ar_receipts" => new { items = await ar.ListReceiptsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_ar_notes" => new { items = await notes.ListNotesAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
