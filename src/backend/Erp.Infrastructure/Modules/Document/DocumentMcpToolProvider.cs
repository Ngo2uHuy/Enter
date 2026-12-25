using System.Text.Json;
using Erp.Core.Modules.Document.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Infrastructure.Modules.Document;

public sealed class DocumentMcpToolProvider(
    DocumentCollaborationService collab,
    DocumentFileAdministration files,
    DocumentTemplateAdministration templates,
    DocumentSigningAdministration signing) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_search_documents", McpScopes.ReadDocuments, "Tìm kiếm nhanh tài liệu và chứng từ theo từ khóa.", true, true,
        [
            new("query", "string", "Từ khóa tìm kiếm tài liệu.", true),
            new("limit", "integer", "Số kết quả tối đa (1–200).", false),
        ]),
        new("erp_list_document_tasks", McpScopes.ReadDocuments, "Liệt kê các tác vụ cộng tác gắn trên chứng từ.", true, true, McpToolArgs.LimitProp),
        new("erp_list_document_files", McpScopes.ReadDocuments, "Liệt kê tệp đính kèm trong công ty.", true, true, McpToolArgs.LimitProp),
        new("erp_list_document_templates", McpScopes.ReadDocuments, "Liệt kê mẫu in chứng từ (PDF/HTML).", true, true, McpToolArgs.LimitProp),
        new("erp_list_signing_certificates", McpScopes.ReadDocuments, "Liệt kê chứng thư số ký tài liệu.", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_search_documents" => new { items = await collab.SearchAsync(McpToolArgs.ReqStr(args, "query"), McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_document_tasks" => new { items = await collab.ListTasksAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_document_files" => new { items = await files.ListAsync(null, null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_document_templates" => new { items = await templates.ListTemplatesAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_signing_certificates" => new { items = await signing.ListCertificatesAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
