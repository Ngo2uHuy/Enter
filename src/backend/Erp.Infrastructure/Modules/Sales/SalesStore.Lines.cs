using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Sales;

public sealed partial class SalesStore
{
    public Task<bool> IsActiveCustomerAsync(Guid customerId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM master.party p WHERE p.tenant_id = @tenant AND p.id = @id AND p.is_customer AND p.status = 'active' AND NOT EXISTS (SELECT 1 FROM master.party_company_override o WHERE o.tenant_id = @tenant AND o.company_id = @company AND o.party_id = p.id AND o.status <> 'active'))", r => r.GetBoolean(0), ct, C(new SqlParam("id", customerId)));

    public Task<SalesLinePolicy?> GetLinePolicyAsync(Guid itemId, Guid? uomId, Guid? priceListId, string currency, DateOnly date, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("""
            SELECT i.id, u.id, i.base_uom_id, CASE WHEN u.id = i.base_uom_id THEN 1 ELSE cv.factor END,
                   u.decimal_precision, b.decimal_precision, p.id, p.row_version, p.unit_price, p.max_discount_pct, c.minor_unit
            FROM master.item i
            JOIN master.uom b ON b.tenant_id = i.tenant_id AND b.id = i.base_uom_id AND b.status = 'active'
            JOIN master.uom u ON u.tenant_id = i.tenant_id AND u.id = COALESCE(@uom, i.base_uom_id) AND u.status = 'active'
            LEFT JOIN master.item_uom_conversion cv ON cv.tenant_id = i.tenant_id AND cv.item_id = i.id
                AND cv.from_uom_id = u.id AND cv.to_uom_id = i.base_uom_id AND cv.status = 'active'
            JOIN sales.price_list p ON p.tenant_id = @tenant AND p.company_id = @company AND p.item_id = i.id
                AND p.currency_code = @currency AND p.status = 'active' AND p.approved_by IS NOT NULL
                AND p.effective_from <= @date AND (p.effective_to IS NULL OR p.effective_to >= @date)
                AND (@price::uuid IS NULL OR p.id = @price)
            JOIN platform.currency c ON c.code = p.currency_code AND c.active
            WHERE i.tenant_id = @tenant AND i.id = @item AND i.status = 'active'
                AND (u.id = i.base_uom_id OR cv.id IS NOT NULL)
            ORDER BY p.effective_from DESC, p.code, p.id LIMIT 1
            FOR SHARE OF i, b, u, p, c
            """, r => new SalesLinePolicy(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetDecimal(3), (int)r.GetInt64(4), (int)r.GetInt64(5), r.GetGuid(6), r.GetInt64(7), r.GetDecimal(8), r.GetDecimal(9), (int)r.GetInt64(10)), ct,
            C(new SqlParam("item", itemId), new SqlParam("uom", uomId, NpgsqlDbType.Uuid), new SqlParam("price", priceListId, NpgsqlDbType.Uuid), new SqlParam("currency", currency), new SqlParam("date", date, NpgsqlDbType.Date)));

    private const string LineSelect = "SELECT id, line_no, item_id, uom_id, base_uom_id, conversion_factor, quantity, base_quantity, delivered_qty, billed_qty, unit_price, discount_pct, max_discount_pct, tax_rate, net_amount, tax_amount, total_amount, delivery_date, price_list_id, price_list_version, minor_unit, quantity_scale, base_quantity_scale FROM sales.sales_order_line WHERE tenant_id = @tenant AND company_id = @company AND sales_order_id = @order ORDER BY line_no";
    private async Task<SalesOrderDto?> WithLinesAsync(SalesOrderDto? order, CancellationToken ct)
        => order is null ? null : order with { Lines = await db.QueryAsync(LineSelect, ReadLine, ct, C(new SqlParam("order", order.Id))).ConfigureAwait(false) };

    public async Task SaveOrderLinesAsync(Guid orderId, IReadOnlyList<SalesOrderLineDto> lines, CancellationToken ct)
    {
        await db.ExecuteAsync("DELETE FROM sales.sales_order_line WHERE tenant_id = @tenant AND company_id = @company AND sales_order_id = @order AND NOT (id = ANY(@ids)) AND delivered_qty = 0 AND billed_qty = 0", ct,
            C(new SqlParam("order", orderId), new SqlParam("ids", lines.Select(l => l.Id).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid))).ConfigureAwait(false);
        foreach (var l in lines)
        {
            await db.ExecuteAsync("""
                INSERT INTO sales.sales_order_line (tenant_id, company_id, sales_order_id, id, line_no, item_id, uom_id, base_uom_id, conversion_factor,
                    quantity, base_quantity, delivered_qty, billed_qty, unit_price, discount_pct, max_discount_pct, tax_rate, net_amount, tax_amount, total_amount,
                    delivery_date, price_list_id, price_list_version, minor_unit, quantity_scale, base_quantity_scale)
                VALUES (@tenant, @company, @order, @id, @no, @item, @uom, @baseuom, @factor, @qty, @baseqty, @delivered, @billed, @price, @discount, @maxdiscount,
                    @tax, @net, @vat, @total, @date, @pl, @plver, @scale, @qtyscale, @basescale)
                ON CONFLICT (tenant_id, company_id, sales_order_id, id) DO UPDATE SET line_no = EXCLUDED.line_no, item_id = EXCLUDED.item_id,
                    uom_id = EXCLUDED.uom_id, base_uom_id = EXCLUDED.base_uom_id, conversion_factor = EXCLUDED.conversion_factor,
                    quantity = EXCLUDED.quantity, base_quantity = EXCLUDED.base_quantity, unit_price = EXCLUDED.unit_price,
                    discount_pct = EXCLUDED.discount_pct, max_discount_pct = EXCLUDED.max_discount_pct, tax_rate = EXCLUDED.tax_rate,
                    net_amount = EXCLUDED.net_amount, tax_amount = EXCLUDED.tax_amount, total_amount = EXCLUDED.total_amount,
                    delivery_date = EXCLUDED.delivery_date, price_list_id = EXCLUDED.price_list_id, price_list_version = EXCLUDED.price_list_version, minor_unit = EXCLUDED.minor_unit, quantity_scale = EXCLUDED.quantity_scale, base_quantity_scale = EXCLUDED.base_quantity_scale
                """, ct, C(new SqlParam("order", orderId), new SqlParam("id", l.Id), new SqlParam("no", (long)l.LineNo), new SqlParam("item", l.ItemId),
                new SqlParam("uom", l.UomId), new SqlParam("baseuom", l.BaseUomId), new SqlParam("factor", D(l.ConversionFactor)), new SqlParam("qty", D(l.Quantity)),
                new SqlParam("baseqty", D(l.BaseQuantity)), new SqlParam("delivered", D(l.DeliveredQty)), new SqlParam("billed", D(l.BilledQty)), new SqlParam("price", D(l.UnitPrice)),
                new SqlParam("discount", D(l.DiscountPct)), new SqlParam("maxdiscount", D(l.MaxDiscountPct)), new SqlParam("tax", D(l.TaxRate)), new SqlParam("net", D(l.NetAmount)),
                new SqlParam("vat", D(l.TaxAmount)), new SqlParam("total", D(l.TotalAmount)), new SqlParam("date", l.DeliveryDate, NpgsqlDbType.Date),
                new SqlParam("pl", l.PriceListId, NpgsqlDbType.Uuid), new SqlParam("plver", l.PriceListVersion, NpgsqlDbType.Bigint), new SqlParam("scale", (long)l.MinorUnit), new SqlParam("qtyscale", (long)l.QuantityScale), new SqlParam("basescale", (long)l.BaseQuantityScale))).ConfigureAwait(false);
        }
    }

    public async Task UpdateLineFulfillmentAsync(Guid orderId, Guid lineId, decimal delivered, decimal billed, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE sales.sales_order_line SET delivered_qty = @delivered, billed_qty = @billed WHERE tenant_id = @tenant AND company_id = @company AND sales_order_id = @order AND id = @id AND @delivered BETWEEN delivered_qty AND quantity AND @billed BETWEEN billed_qty AND quantity", ct,
            C(new SqlParam("order", orderId), new SqlParam("id", lineId), new SqlParam("delivered", delivered), new SqlParam("billed", billed))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }
    public Task<decimal> GetDeliveryBilledQtyAsync(Guid deliveryId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT COALESCE(sum(billable_qty), 0) FROM sales.invoice_request WHERE tenant_id = @tenant AND company_id = @company AND delivery_id = @id AND status <> 'cancelled'", r => r.GetDecimal(0), ct, C(new SqlParam("id", deliveryId)));
    private static decimal D(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    private static SalesOrderLineDto ReadLine(DbDataReader r) => new(r.GetGuid(0), (int)r.GetInt64(1), r.GetGuid(2), r.GetGuid(3), r.GetGuid(4),
        DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)),
        DecimalText.Format(r.GetDecimal(10)), DecimalText.Format(r.GetDecimal(11)), DecimalText.Format(r.GetDecimal(12)), DecimalText.Format(r.GetDecimal(13)), DecimalText.Format(r.GetDecimal(14)),
        DecimalText.Format(r.GetDecimal(15)), DecimalText.Format(r.GetDecimal(16)), r.GetFieldValue<DateOnly>(17), r.GetNullableGuid(18), r.IsDBNull(19) ? null : r.GetInt64(19), (int)r.GetInt64(20))
    { QuantityScale = (int)r.GetInt64(21), BaseQuantityScale = (int)r.GetInt64(22) };
}
