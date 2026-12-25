using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.Treasury.Application;

namespace Erp.Infrastructure.Modules.Treasury;

public sealed class TreasuryMcpToolProvider(
    TreasuryAccountService accounts,
    TreasuryPaymentService payments,
    TreasuryReconService recon,
    TreasuryBatchAndLoanService loans) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_cash_accounts", McpScopes.ReadTreasury, "Liệt kê quỹ tiền mặt và tài khoản ngân hàng.", true, true, McpToolArgs.LimitProp),
        new("erp_list_cash_transfers", McpScopes.ReadTreasury, "Liệt kê giao dịch chuyển tiền nội bộ giữa các tài khoản.", true, true, McpToolArgs.LimitProp),
        new("erp_list_cash_payments", McpScopes.ReadTreasury, "Liệt kê phiếu chi / ủy nhiệm chi thanh toán.", true, true, McpToolArgs.LimitProp),
        new("erp_list_bank_statements", McpScopes.ReadTreasury, "Liệt kê dòng sao kê ngân hàng phục vụ đối soát.", true, true, McpToolArgs.LimitProp),
        new("erp_list_bank_loans", McpScopes.ReadTreasury, "Liệt kê các khế ước vay ngân hàng.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_cash_accounts" => new { items = await accounts.ListAccountsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_cash_transfers" => new { items = await accounts.ListTransfersAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_cash_payments" => new { items = await payments.ListPaymentsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_bank_statements" => new { items = await recon.ListStatementsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_bank_loans" => new { items = await loans.ListLoansAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
