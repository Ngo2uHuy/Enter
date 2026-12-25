using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.Tax.Application;

namespace Erp.Infrastructure.Modules.Tax;

public sealed class TaxMcpToolProvider(
    TaxCodeAdministration taxCodes,
    TaxReturnAndRegisterService returns,
    TaxEinvoiceIssueService einvoices,
    TaxFctAndPitService fctPit) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_tax_codes", McpScopes.ReadTax, "Liệt kê danh mục mã thuế GTGT/TNDN/TNCN.", true, true, McpToolArgs.LimitProp),
        new("erp_list_tax_returns", McpScopes.ReadTax, "Liệt kê danh sách tờ khai thuế.", true, true, McpToolArgs.LimitProp),
        new("erp_list_vat_facts", McpScopes.ReadTax, "Liệt kê bảng kê hóa đơn thuế GTGT đầu ra / đầu vào.", true, true, McpToolArgs.LimitProp),
        new("erp_list_cit_working_papers", McpScopes.ReadTax, "Liệt kê bảng tính thuế thu nhập doanh nghiệp (TNDN / CIT).", true, true, McpToolArgs.LimitProp),
        new("erp_list_einvoices", McpScopes.ReadTax, "Liệt kê danh sách hóa đơn điện tử đã phát hành.", true, true, McpToolArgs.LimitProp),
        new("erp_list_fct_records", McpScopes.ReadTax, "Liệt kê chứng từ thuế nhà thầu nước ngoài (FCT).", true, true, McpToolArgs.LimitProp),
        new("erp_list_pit_certificates", McpScopes.ReadTax, "Liệt kê chứng từ khấu trừ thuế TNCN (PIT).", true, true, McpToolArgs.LimitProp),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct) => toolName switch
    {
        "erp_list_tax_codes" => new { items = await taxCodes.ListAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_tax_returns" => new { items = await returns.ListReturnsAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_vat_facts" => new { items = await returns.ListVatFactsAsync(null, McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_cit_working_papers" => new { items = await returns.ListCitAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_einvoices" => new { items = await einvoices.ListAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_fct_records" => new { items = await fctPit.ListFctAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        "erp_list_pit_certificates" => new { items = await fctPit.ListPitCertificatesAsync(McpToolArgs.Limit(args), ct).ConfigureAwait(false) },
        _ => null,
    };
}
