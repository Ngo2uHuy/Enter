using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Purchasing;

public sealed partial class PurchasingStore
{
    public Task<bool> HasLegacyOrderReferencesAsync(Guid poId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM purchasing.goods_receipt WHERE tenant_id = @tenant AND company_id = @company AND po_id = @po) OR EXISTS (SELECT 1 FROM purchasing.invoice_match WHERE tenant_id = @tenant AND company_id = @company AND po_id = @po)",
            r => r.GetBoolean(0), ct, C(new SqlParam("po", poId)));

    public async Task<SupplierInvoiceMatchSource?> GetSupplierInvoiceMatchSourceAsync(Guid invoiceId, CancellationToken ct)
    {
        var source = await db.QuerySingleOrDefaultAsync("SELECT party_id, currency_code, subtotal_amount, state, created_by FROM payables.supplier_invoice WHERE tenant_id = @tenant AND company_id = @company AND id = @invoice FOR UPDATE",
            r => new SupplierInvoiceMatchSource(r.GetGuid(0), r.GetString(1), DecimalText.Format(r.GetDecimal(2)), r.GetString(3)) { CreatedBy = r.GetGuid(4) }, ct, C(new SqlParam("invoice", invoiceId))).ConfigureAwait(false);
        if (source is null) return null;
        var lines = await db.QueryAsync("SELECT id,line_no,description,quantity,net_amount,tax_amount,po_id,po_line_id,receipt_id FROM payables.supplier_invoice_line WHERE tenant_id=@tenant AND company_id=@company AND invoice_id=@invoice ORDER BY line_no",
            r => new Erp.Core.Modules.Payables.Contracts.SupplierInvoiceLineDto(r.GetGuid(0), r.GetInt32(1), r.GetString(2), DecimalText.Format(r.GetDecimal(3)), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetNullableGuid(6), r.GetNullableGuid(7), r.GetNullableGuid(8)), ct, C(new SqlParam("invoice", invoiceId))).ConfigureAwait(false);
        return source with { Lines = lines };
    }

    public Task<decimal> GetOtherAllocatedQuantityAsync(Guid invoiceId, Guid? invoiceLineId, Guid poId, Guid? poLineId, Guid? receiptId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT coalesce(sum(m.invoice_qty),0) FROM purchasing.invoice_match m JOIN payables.supplier_invoice i ON i.tenant_id=m.tenant_id AND i.company_id=m.company_id AND i.id=m.supplier_invoice_id WHERE m.tenant_id=@tenant AND m.company_id=@company AND m.po_id=@po AND m.po_line_id IS NOT DISTINCT FROM @line AND (@receipt::uuid IS NULL OR m.receipt_id=@receipt) AND m.is_current AND i.state <> 'cancelled' AND NOT (m.supplier_invoice_id=@invoice AND m.invoice_line_id IS NOT DISTINCT FROM @invoiceLine)",
            r => r.GetDecimal(0), ct, C(new SqlParam("po", poId), SqlParam.Uuid("line", poLineId), SqlParam.Uuid("receipt", receiptId), new SqlParam("invoice", invoiceId), SqlParam.Uuid("invoiceLine", invoiceLineId)));

    public Task<bool> IsActiveSupplierAsync(Guid supplierId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM master.party p WHERE p.tenant_id = @tenant AND p.id = @id AND p.is_supplier AND p.status = 'active' AND NOT EXISTS (SELECT 1 FROM master.party_company_override o WHERE o.tenant_id = @tenant AND o.company_id = @company AND o.party_id = p.id AND o.status <> 'active'))",
            r => r.GetBoolean(0), ct, C(new SqlParam("id", supplierId)));

    public Task<PurchaseOrderLinePolicy?> GetOrderLinePolicyAsync(Guid itemId, string currency, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("""
            SELECT u.id, u.code, u.decimal_precision, i.sku, i.name, c.minor_unit
            FROM master.item i JOIN master.uom u ON u.tenant_id = i.tenant_id AND u.id = i.base_uom_id AND u.status = 'active'
            JOIN platform.currency c ON c.code = @currency AND c.active
            WHERE i.tenant_id = @tenant AND i.id = @item AND i.status = 'active'
            FOR SHARE OF i, u, c
            """, r => new PurchaseOrderLinePolicy(r.GetGuid(0), r.GetString(1), (int)r.GetInt64(2), r.GetString(3), r.GetString(4), (int)r.GetInt64(5)),
            ct, C(new SqlParam("item", itemId), new SqlParam("currency", currency)));

    private const string PoLineSelect = """
        SELECT l.po_id, l.id, l.line_no, l.item_id, l.item_code, l.item_name, l.base_uom_id, l.base_uom_code, l.quantity_scale,
            l.quantity, l.received_qty, l.unit_price, l.total_amount, l.delivery_date,
            EXISTS (SELECT 1 FROM purchasing.goods_receipt r WHERE r.tenant_id = l.tenant_id AND r.company_id = l.company_id AND r.po_id = l.po_id AND r.po_line_id = l.id)
                OR EXISTS (SELECT 1 FROM purchasing.invoice_match m WHERE m.tenant_id = l.tenant_id AND m.company_id = l.company_id AND m.po_id = l.po_id AND m.po_line_id = l.id), l.minor_unit
        FROM purchasing.purchase_order_line l WHERE l.tenant_id = @tenant AND l.company_id = @company AND l.po_id = ANY(@orders)
        ORDER BY l.po_id, l.line_no
        """;

    private async Task<IReadOnlyList<PurchaseOrderDto>> WithOrderLinesAsync(IReadOnlyList<PurchaseOrderDto> orders, CancellationToken ct)
    {
        if (orders.Count == 0) return orders;
        var lines = await db.QueryAsync(PoLineSelect, r => (OrderId: r.GetGuid(0), Line: ReadPoLine(r)), ct,
            C(new SqlParam("orders", orders.Select(o => o.Id).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid))).ConfigureAwait(false);
        var grouped = lines.ToLookup(l => l.OrderId, l => l.Line);
        return orders.Select(o => o with { Lines = grouped[o.Id].ToArray() }).ToArray();
    }

    private async Task<PurchaseOrderDto?> WithOrderLinesAsync(PurchaseOrderDto? order, CancellationToken ct)
        => order is null ? null : (await WithOrderLinesAsync(new[] { order }, ct).ConfigureAwait(false))[0];

    public async Task SaveOrderLinesAsync(Guid poId, IReadOnlyList<PurchaseOrderLineDto> lines, CancellationToken ct)
    {
        await db.ExecuteAsync("DELETE FROM purchasing.purchase_order_line WHERE tenant_id = @tenant AND company_id = @company AND po_id = @po AND NOT (id = ANY(@ids))", ct,
            C(new SqlParam("po", poId), new SqlParam("ids", lines.Select(l => l.Id).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid))).ConfigureAwait(false);
        foreach (var l in lines)
            await db.ExecuteAsync("""
                INSERT INTO purchasing.purchase_order_line (tenant_id, company_id, po_id, id, line_no, item_id, item_code, item_name,
                    base_uom_id, base_uom_code, quantity_scale, quantity, received_qty, unit_price, total_amount, delivery_date, minor_unit)
                VALUES (@tenant, @company, @po, @id, @no, @item, @code, @name, @uom, @ucode, @scale, @qty, @received, @price, @total, @date, @minor)
                ON CONFLICT (tenant_id, company_id, po_id, id) DO UPDATE SET line_no = EXCLUDED.line_no, item_id = EXCLUDED.item_id,
                    item_code = EXCLUDED.item_code, item_name = EXCLUDED.item_name, base_uom_id = EXCLUDED.base_uom_id,
                    base_uom_code = EXCLUDED.base_uom_code, quantity_scale = EXCLUDED.quantity_scale,
                    quantity = EXCLUDED.quantity, unit_price = EXCLUDED.unit_price, total_amount = EXCLUDED.total_amount, delivery_date = EXCLUDED.delivery_date, minor_unit = EXCLUDED.minor_unit
                """, ct, C(new SqlParam("po", poId), new SqlParam("id", l.Id), new SqlParam("no", l.LineNo), new SqlParam("item", l.ItemId),
                    new SqlParam("code", l.ItemCode), new SqlParam("name", l.ItemName), new SqlParam("uom", l.BaseUomId), new SqlParam("ucode", l.BaseUomCode),
                    new SqlParam("scale", l.QuantityScale), new SqlParam("qty", ReadPoDecimal(l.Quantity)), new SqlParam("received", ReadPoDecimal(l.ReceivedQty)),
                    new SqlParam("price", ReadPoDecimal(l.UnitPrice)), new SqlParam("total", ReadPoDecimal(l.TotalAmount)), new SqlParam("date", l.DeliveryDate, NpgsqlDbType.Date), new SqlParam("minor", l.MinorUnit))).ConfigureAwait(false);
    }

    public async Task UpdateReceivedLineAsync(Guid poId, Guid lineId, decimal receivedQty, CancellationToken ct)
    {
        var count = await db.ExecuteAsync("UPDATE purchasing.purchase_order_line SET received_qty = @qty WHERE tenant_id = @tenant AND company_id = @company AND po_id = @po AND id = @line", ct,
            C(new SqlParam("qty", receivedQty), new SqlParam("po", poId), new SqlParam("line", lineId))).ConfigureAwait(false);
        if (count != 1) throw new ErpException(PlatformErrors.NotFound("purchase order line"));
    }

    private static PurchaseOrderLineDto ReadPoLine(DbDataReader r)
        => new(r.GetGuid(1), r.GetInt32(2), r.GetGuid(3), r.GetString(4), r.GetString(5), r.GetGuid(6), r.GetString(7), r.GetInt32(8),
            DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), DecimalText.Format(r.GetDecimal(11)), DecimalText.Format(r.GetDecimal(12)), r.GetFieldValue<DateOnly>(13), r.GetBoolean(14), r.GetInt32(15));
    private static decimal ReadPoDecimal(string value) => DecimalText.TryParse(value, 8, 20, out var result)
        ? result : throw new ErpException(PlatformErrors.InvalidField("lines", "pur.input.invalid", "Invalid PO line decimal."));
}
