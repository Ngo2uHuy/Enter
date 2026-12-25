using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.Payroll.Application;

namespace Erp.Infrastructure.Modules.Payroll;

public sealed class PayrollMcpToolProvider(PayrollInsuranceService insurance) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_insurance_policies", McpScopes.ReadPayroll, "Liệt kê tham số tỷ lệ & trần đóng BHXH/BHYT/BHTN/KPCĐ.", true, true, McpToolArgs.LimitProp),
        new("erp_list_insurance_declarations", McpScopes.ReadPayroll, "Liệt kê bảng kê khai bảo hiểm xã hội theo kỳ.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_insurance_policies" => new { items = await insurance.ListPoliciesAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_insurance_declarations" => new { items = await insurance.ListDeclarationsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
