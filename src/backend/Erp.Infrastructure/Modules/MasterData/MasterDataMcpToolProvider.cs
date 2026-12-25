using System.Text.Json;
using Erp.Core.Modules.MasterData.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.MasterData;

public sealed class MasterDataMcpToolProvider(
    PartyAdministration parties,
    ItemUomAdministration items,
    CoaAdministration coa,
    FxRateAdministration fx,
    PaymentTermAdministration terms) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_parties", McpScopes.ReadMasterData, "Liệt kê danh sách đối tác (khách hàng / nhà cung cấp).", true, true, McpToolArgs.LimitProp, TenantScoped: true),
        new("erp_list_items", McpScopes.ReadMasterData, "Liệt kê danh mục mặt hàng / SKU.", true, true, McpToolArgs.LimitProp, TenantScoped: true),
        new("erp_list_uoms", McpScopes.ReadMasterData, "Liệt kê danh mục đơn vị tính (ĐVT).", true, true, McpToolArgs.LimitProp, TenantScoped: true),
        new("erp_list_coa_accounts", McpScopes.ReadMasterData, "Liệt kê hệ thống tài khoản kế toán (Chart of Accounts).", true, true, McpToolArgs.LimitProp),
        new("erp_list_fx_rates", McpScopes.ReadMasterData, "Liệt kê bảng tỷ giá hối đoái.", true, true, McpToolArgs.LimitProp),
        new("erp_list_payment_terms", McpScopes.ReadMasterData, "Liệt kê danh mục điều khoản thanh toán.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_parties" => new { items = await parties.ListAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_items" => new { items = await items.ListItemsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_uoms" => new { items = await items.ListUomsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_coa_accounts" => new { items = await coa.ListAccountsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_fx_rates" => new { items = await fx.ListRatesAsync(null, null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_payment_terms" => new { items = await terms.ListPaymentTermsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
