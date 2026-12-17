using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Purchasing;

public sealed partial class PurchasingStore
{
    public Task<bool> IsActiveReceiptWarehouseAsync(Guid warehouseId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM platform.warehouse WHERE tenant_id = @tenant AND company_id = @company AND id = @warehouse AND state = 'active')",
            r => r.GetBoolean(0), ct, C(new SqlParam("warehouse", warehouseId)));

    private const string DocSelect = "SELECT id, receipt_no, po_id, warehouse_id, receipt_date, currency_code, total_amount, ledger_id, functional_currency, functional_scale, functional_amount, policy_version, status, created_by, posted_by, row_version, journal_id FROM purchasing.goods_receipt_document WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<ReceiptDocumentDto>> ListReceiptDocumentsAsync(int limit, IReadOnlySet<Guid>? warehouseIds, CancellationToken ct)
        => await WithReceiptLinesAsync(await db.QueryAsync(DocSelect + "AND (@warehouses::uuid[] IS NULL OR warehouse_id = ANY(@warehouses)) ORDER BY created_at DESC, id LIMIT @limit", ReadDocument, ct,
            C(new SqlParam("limit", limit), new SqlParam("warehouses", warehouseIds?.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid))).ConfigureAwait(false), ct).ConfigureAwait(false);

    public async Task<ReceiptDocumentDto?> GetReceiptDocumentAsync(Guid id, CancellationToken ct)
    {
        var document = await db.QuerySingleOrDefaultAsync(DocSelect + "AND id = @id", ReadDocument, ct, C(new SqlParam("id", id))).ConfigureAwait(false);
        return document is null ? null : (await WithReceiptLinesAsync(new[] { document }, ct).ConfigureAwait(false))[0];
    }

    private async Task<IReadOnlyList<ReceiptDocumentDto>> WithReceiptLinesAsync(IReadOnlyList<ReceiptDocumentDto> documents, CancellationToken ct)
    {
        if (documents.Count == 0) return documents;
        var rows = await db.QueryAsync(GrSel + "AND receipt_document_id = ANY(@documents) ORDER BY receipt_document_id, document_line_no", ReadGr, ct,
            C(new SqlParam("documents", documents.Select(d => d.Id).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid))).ConfigureAwait(false);
        var grouped = rows.ToLookup(r => r.ReceiptDocumentId!.Value);
        return documents.Select(d => d with { Lines = grouped[d.Id].ToArray() }).ToArray();
    }

    public Task InsertReceiptDocumentAsync(ReceiptDocumentDto document, CancellationToken ct)
        => db.ExecuteAsync("""
            INSERT INTO purchasing.goods_receipt_document (tenant_id, company_id, id, receipt_no, po_id, warehouse_id, receipt_date,
                currency_code, total_amount, ledger_id, functional_currency, functional_scale, functional_amount, policy_version, line_count, status, created_by)
            VALUES (@tenant, @company, @id, @no, @po, @warehouse, @date, @currency, @total, @ledger, @functional_currency, @scale,
                @functional, @policy, @count, 'draft', @actor)
            """, ct, C(new SqlParam("id", document.Id), new SqlParam("no", document.ReceiptNo), new SqlParam("po", document.PoId),
                new SqlParam("warehouse", document.WarehouseId), new SqlParam("date", document.ReceiptDate, NpgsqlDbType.Date),
                new SqlParam("currency", document.CurrencyCode), new SqlParam("total", ReadPoDecimal(document.TotalAmount)),
                new SqlParam("ledger", document.LedgerId), new SqlParam("functional_currency", document.FunctionalCurrency),
                new SqlParam("scale", document.FunctionalScale), new SqlParam("functional", ReadPoDecimal(document.FunctionalAmount)),
                new SqlParam("policy", document.PolicyVersion), new SqlParam("count", document.Lines.Count), new SqlParam("actor", document.CreatedBy)));

    public async Task SealReceiptDocumentAsync(Guid id, Guid journalId, Guid actor, CancellationToken ct)
    {
        var count = await db.ExecuteAsync("UPDATE purchasing.goods_receipt_document SET status = 'posted', journal_id = @journal, posted_by = @actor WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND status = 'draft'", ct,
            C(new SqlParam("id", id), new SqlParam("journal", journalId), new SqlParam("actor", actor))).ConfigureAwait(false);
        if (count != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static ReceiptDocumentDto ReadDocument(DbDataReader r)
        => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), r.GetFieldValue<DateOnly>(4), r.GetString(5),
            DecimalText.Format(r.GetDecimal(6)), r.GetGuid(7), r.GetString(8), r.GetInt32(9), DecimalText.Format(r.GetDecimal(10)),
            r.GetString(11), r.GetString(12), r.GetGuid(13), r.GetNullableGuid(14), r.GetInt64(15), [])
        { JournalId = r.GetNullableGuid(16) };
}
