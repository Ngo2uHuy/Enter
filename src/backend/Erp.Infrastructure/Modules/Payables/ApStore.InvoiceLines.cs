using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Payables.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.Payables;

public sealed partial class ApStore
{
    public Task ClearInvoiceMatchesAsync(Guid id, CancellationToken ct)
        => db.ExecuteAsync("UPDATE purchasing.invoice_match SET is_current=false,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND supplier_invoice_id=@id AND is_current", ct, C(new SqlParam("id", id)));
    public Task LockInvoiceSourcesAsync(Guid id, CancellationToken ct)
        => db.ExecuteAsync("SELECT payables.lock_invoice_match_sources(@tenant,@company,@id)", ct, C(new SqlParam("id", id)));

    public async Task<SupplierInvoiceDto?> LockInvoiceAsync(Guid id, CancellationToken ct)
    {
        var invoice = await db.QuerySingleOrDefaultAsync(InvSel + "AND id = @id FOR UPDATE", ReadInv, ct, C(new SqlParam("id", id))).ConfigureAwait(false);
        if (invoice is null) return null;
        return invoice with { Lines = await ListInvoiceLinesAsync(id, ct).ConfigureAwait(false), MatchReady = await IsInvoiceMatchReadyAsync(id, ct).ConfigureAwait(false) };
    }

    public Task<bool> IsInvoiceMatchReadyAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT payables.invoice_match_ready(@tenant,@company,@id)", r => r.GetBoolean(0), ct, C(new SqlParam("id", id)));

    private async Task<IReadOnlyList<SupplierInvoiceLineDto>> ListInvoiceLinesAsync(Guid id, CancellationToken ct)
        => await db.QueryAsync("SELECT id,line_no,description,quantity,net_amount,tax_amount,po_id,po_line_id,receipt_id FROM payables.supplier_invoice_line WHERE tenant_id=@tenant AND company_id=@company AND invoice_id=@id ORDER BY line_no",
            r => new SupplierInvoiceLineDto(r.GetGuid(0), r.GetInt32(1), r.GetString(2), DecimalText.Format(r.GetDecimal(3)), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetNullableGuid(6), r.GetNullableGuid(7), r.GetNullableGuid(8)), ct, C(new SqlParam("id", id))).ConfigureAwait(false);

    public async Task InsertInvoiceLinesAsync(Guid invoiceId, IReadOnlyList<SupplierInvoiceLineDto> lines, CancellationToken ct)
    {
        foreach (var line in lines)
        {
            await db.ExecuteAsync("INSERT INTO payables.supplier_invoice_line (tenant_id,company_id,invoice_id,id,line_no,description,quantity,net_amount,tax_amount,po_id,po_line_id,receipt_id) VALUES (@tenant,@company,@invoice,@id,@no,@description,@qty,@net,@tax,@po,@poLine,@receipt)", ct,
                C(new SqlParam("invoice", invoiceId), new SqlParam("id", line.Id), new SqlParam("no", line.LineNo), new SqlParam("description", line.Description),
                    new SqlParam("qty", Parse(line.Quantity)), new SqlParam("net", Parse(line.NetAmount)), new SqlParam("tax", Parse(line.TaxAmount)),
                    SqlParam.Uuid("po", line.PoId), SqlParam.Uuid("poLine", line.PoLineId), SqlParam.Uuid("receipt", line.ReceiptId))).ConfigureAwait(false);
        }
        await db.ExecuteAsync("UPDATE payables.supplier_invoice SET lines_sealed=true WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ct, C(new SqlParam("id", invoiceId))).ConfigureAwait(false);
    }

    private static decimal Parse(string value) => DecimalText.TryParse(value, 8, 20, out var amount) ? amount : throw new InvalidOperationException("Validated invoice decimal required.");
}
