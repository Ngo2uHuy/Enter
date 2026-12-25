using System.Text.Json;
using Erp.Core.Modules.Finance.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.Finance;

public sealed class FinanceMcpToolProvider(
    LedgerAdministration ledgers,
    FiscalPeriodAdministration periods,
    FinanceOperationsService ops,
    FinanceProvisionService provisions,
    FinanceReportingAndCloseService reporting) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_ledgers", McpScopes.ReadFinance, "Liệt kê danh sách sổ cái kế toán.", true, true, McpToolArgs.LimitProp),
        new("erp_list_fiscal_periods", McpScopes.ReadFinance, "Liệt kê danh sách kỳ kế toán và trạng thái đóng/mở.", true, true, McpToolArgs.LimitProp),
        new("erp_list_statutory_reports", McpScopes.ReadFinance, "Liệt kê các đợt chạy báo cáo tài chính luật định (VAS/IFRS).", true, true, McpToolArgs.LimitProp),
        new("erp_list_closing_runs", McpScopes.ReadFinance, "Liệt kê các đợt kết chuyển khóa sổ cuối kỳ.", true, true, McpToolArgs.LimitProp),
        new("erp_list_fx_revaluations", McpScopes.ReadFinance, "Liệt kê các đợt đánh giá lại chênh lệch tỷ giá cuối kỳ.", true, true, McpToolArgs.LimitProp),
        new("erp_list_provisions", McpScopes.ReadFinance, "Liệt kê các bút toán trích lập dự phòng.", true, true, McpToolArgs.LimitProp),
        new("erp_list_recurring_templates", McpScopes.ReadFinance, "Liệt kê các mẫu bút toán định kỳ.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_ledgers" => new { items = await ledgers.ListLedgersAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_fiscal_periods" => new { items = await periods.ListPeriodsAsync(null, null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_statutory_reports" => new { items = await reporting.ListStatutoryReportsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_closing_runs" => new { items = await reporting.ListClosingRunsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_fx_revaluations" => new { items = await ops.ListFxRevalsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_provisions" => new { items = await provisions.ListAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_recurring_templates" => new { items = await ops.ListRecurringAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
