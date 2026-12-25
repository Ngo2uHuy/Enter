using System.Text.Json;
using Erp.Core.Modules.Crm.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.Crm;

public sealed class CrmMcpToolProvider(CrmService crm) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_crm_leads", McpScopes.ReadCrm, "Liệt kê danh sách khách hàng tiềm năng (CRM Leads).", true, true, McpToolArgs.LimitProp),
        new("erp_list_crm_contacts", McpScopes.ReadCrm, "Liệt kê danh sách người liên hệ CRM.", true, true, McpToolArgs.LimitProp),
        new("erp_list_crm_opportunities", McpScopes.ReadCrm, "Liệt kê cơ hội bán hàng & pipeline CRM.", true, true, McpToolArgs.LimitProp),
        new("erp_list_crm_activities", McpScopes.ReadCrm, "Liệt kê hoạt động và lịch hẹn CRM.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_crm_leads" => new { items = await crm.ListLeadsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_crm_contacts" => new { items = await crm.ListContactsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_crm_opportunities" => new { items = await crm.ListOpportunitiesAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_crm_activities" => new { items = await crm.ListActivitiesAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
