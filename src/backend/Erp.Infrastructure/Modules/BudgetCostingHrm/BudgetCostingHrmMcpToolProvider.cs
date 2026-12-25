using System.Text.Json;
using Erp.Core.Modules.BudgetCostingHrm.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.BudgetCostingHrm;

public sealed class BudgetCostingHrmMcpToolProvider(BudgetCostingHrmService svc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_budgets", McpScopes.ReadFinance, "Liệt kê ngân sách theo trung tâm chi phí và tài khoản.", true, true, McpToolArgs.LimitProp),
        new("erp_list_employees", McpScopes.ReadHrm, "Liệt kê hồ sơ nhân viên trong công ty.", true, true, McpToolArgs.LimitProp),
        new("erp_list_payroll_runs", McpScopes.ReadPayroll, "Liệt kê các kỳ tính lương đã chạy.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_budgets" => new { items = await svc.ListBudgetsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_employees" => new { items = await svc.ListEmployeesAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_payroll_runs" => new { items = await svc.ListPayrollRunsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
