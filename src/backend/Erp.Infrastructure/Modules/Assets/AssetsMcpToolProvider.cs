using System.Text.Json;
using Erp.Core.Modules.Assets.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.Assets;

public sealed class AssetsMcpToolProvider(
    AssetLifecycleService assets,
    AssetDepreciationAndDisposalService dep,
    PrepaidToolService ccdc) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_fixed_assets", McpScopes.ReadAssets, "Liệt kê danh sách tài sản cố định (TSCĐ).", true, true, McpToolArgs.LimitProp),
        new("erp_list_depreciation_runs", McpScopes.ReadAssets, "Liệt kê các kỳ chạy khấu hao TSCĐ.", true, true, McpToolArgs.LimitProp),
        new("erp_list_asset_disposals", McpScopes.ReadAssets, "Liệt kê phiếu thanh lý / nhượng bán TSCĐ.", true, true, McpToolArgs.LimitProp),
        new("erp_list_prepaid_tools", McpScopes.ReadAssets, "Liệt kê công cụ dụng cụ (CCDC) và chi phí trả trước (TK 242).", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_fixed_assets" => new { items = await assets.ListAssetsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_depreciation_runs" => new { items = await dep.ListDepRunsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_asset_disposals" => new { items = await dep.ListDisposalsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_prepaid_tools" => new { items = await ccdc.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
