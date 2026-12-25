using System.Text.Json;
using Erp.Core.Modules.Cutover.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.Cutover;

public sealed class CutoverMcpToolProvider(CutoverAdministration cutover) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_cutover_batches", McpScopes.ReadTax, "Liệt kê các lô nhập số dư đầu kỳ và đối soát chuyển đổi (Cutover).", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_cutover_batches" => new { items = await cutover.ListBatchesAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
