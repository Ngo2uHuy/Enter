using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.Payables.Application;

namespace Erp.Infrastructure.Modules.Payables;

public sealed class PayablesMcpToolProvider(
    ApInvoiceService ap,
    ApAdvanceService advances,
    ApInboundInvoiceService inbound) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_ap_invoices", McpScopes.ReadPayables, "Liệt kê hóa đơn phải trả nhà cung cấp (AP).", true, true, McpToolArgs.LimitProp),
        new("erp_list_ap_prepayments", McpScopes.ReadPayables, "Liệt kê khoản ứng trước cho nhà cung cấp.", true, true, McpToolArgs.LimitProp),
        new("erp_list_employee_advances", McpScopes.ReadPayables, "Liệt kê tạm ứng nhân viên (TK 141).", true, true, McpToolArgs.LimitProp),
        new("erp_list_inbound_invoices", McpScopes.ReadPayables, "Liệt kê hóa đơn điện tử đầu vào đã tiếp nhận.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_ap_invoices" => new { items = await ap.ListInvoicesAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_ap_prepayments" => new { items = await ap.ListPrepaymentsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_employee_advances" => new { items = await advances.ListAdvancesAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_inbound_invoices" => new { items = await inbound.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
