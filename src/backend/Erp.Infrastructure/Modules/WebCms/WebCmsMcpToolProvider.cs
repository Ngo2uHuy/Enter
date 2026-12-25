using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.WebCms.Application;

namespace Erp.Infrastructure.Modules.WebCms;

public sealed class WebCmsMcpToolProvider(WebCmsService cms) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_cms_pages", McpScopes.ReadEnterprise, "Liệt kê danh sách trang nội dung Web CMS.", true, true, McpToolArgs.LimitProp),
        new("erp_list_cms_redirects", McpScopes.ReadEnterprise, "Liệt kê quy tắc chuyển hướng URL (Redirect/410).", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_cms_pages" => new { items = await cms.ListPagesAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_cms_redirects" => new { items = await cms.ListRedirectsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
