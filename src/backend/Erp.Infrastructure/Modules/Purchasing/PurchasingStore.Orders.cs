using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Purchasing;

public sealed partial class PurchasingStore
{
    private const string PoSel = "SELECT id, po_no, supplier_party_id, item_id, quantity, received_qty, unit_price, total_amount, tolerance_pct, currency_code, order_date, revision_no, status, created_by, approved_by, row_version FROM purchasing.purchase_order WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<PurchaseOrderDto>> ListOrdersAsync(int limit, CancellationToken ct)
        => await WithOrderLinesAsync(await db.QueryAsync(PoSel + "ORDER BY created_at DESC, id LIMIT @lim", ReadPo, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false), ct).ConfigureAwait(false);
    public async Task<PurchaseOrderDto?> GetOrderAsync(Guid id, CancellationToken ct)
        => await WithOrderLinesAsync(await db.QuerySingleOrDefaultAsync(PoSel + "AND id = @id", ReadPo, ct, C(new SqlParam("id", id))).ConfigureAwait(false), ct).ConfigureAwait(false);
    public async Task<PurchaseOrderDto?> LockOrderAsync(Guid id, CancellationToken ct)
        => await WithOrderLinesAsync(await db.QuerySingleOrDefaultAsync(PoSel + "AND id = @id FOR UPDATE", ReadPo, ct, C(new SqlParam("id", id))).ConfigureAwait(false), ct).ConfigureAwait(false);
    public Task InsertOrderAsync(PurchaseOrderDto o, decimal qty, decimal pr, decimal tot, decimal tol, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO purchasing.purchase_order (tenant_id, company_id, id, po_no, supplier_party_id, item_id, quantity, unit_price, total_amount, tolerance_pct, currency_code, order_date, revision_no, status, created_by) VALUES (@tenant, @company, @id, @no, @sup, @it, @q, @pr, @tot, @tol, @cur, @dt, @rev, @s, @by)",
            ct, C(new SqlParam("id", o.Id), new SqlParam("no", o.PoNo), new SqlParam("sup", o.SupplierPartyId), new SqlParam("it", o.ItemId), new SqlParam("q", qty), new SqlParam("pr", pr), new SqlParam("tot", tot), new SqlParam("tol", tol), new SqlParam("cur", o.CurrencyCode), new SqlParam("dt", o.OrderDate, NpgsqlDbType.Date), new SqlParam("rev", o.RevisionNo), new SqlParam("s", o.Status), new SqlParam("by", o.CreatedBy)));
    public async Task UpdateOrderAsync(PurchaseOrderDto o, decimal qty, decimal recQty, decimal pr, decimal tot, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE purchasing.purchase_order SET quantity = @q, received_qty = @rq, unit_price = @pr, total_amount = @tot, revision_no = @rev, status = @s, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", o.Id), new SqlParam("ver", o.Version), new SqlParam("q", qty), new SqlParam("rq", recQty), new SqlParam("pr", pr), new SqlParam("tot", tot), new SqlParam("rev", o.RevisionNo), new SqlParam("s", o.Status), new SqlParam("ab", o.ApprovedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private const string GrSel = "SELECT id, receipt_no, po_id, warehouse_id, item_id, quantity, returned_qty, unit_cost, receipt_date, status, created_by, posted_by, row_version, uom_id, base_uom_id, received_quantity, conversion_factor, quantity_scale, base_quantity_scale, uom_policy_version, po_line_id, receipt_document_id, document_line_no, functional_amount, inventory_account_id, grni_account_id, account_policy_version, item_code, item_name, uom_code, base_uom_code FROM purchasing.goods_receipt WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<GoodsReceiptDto>> ListReceiptsAsync(int limit, CancellationToken ct, IReadOnlySet<Guid>? warehouseIds = null, bool standalone = false)
        => await db.QueryAsync(GrSel + "AND (@warehouses::uuid[] IS NULL OR warehouse_id = ANY(@warehouses)) AND (NOT @standalone OR receipt_document_id IS NULL) ORDER BY created_at DESC, id LIMIT @lim", ReadGr, ct,
            C(new SqlParam("lim", limit), new SqlParam("warehouses", warehouseIds?.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid), new SqlParam("standalone", standalone))).ConfigureAwait(false);
    public Task<GoodsReceiptDto?> GetReceiptAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(GrSel + "AND id = @id", ReadGr, ct, C(new SqlParam("id", id)));
    public Task<GoodsReceiptDto?> LockReceiptAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(GrSel + "AND id = @id FOR UPDATE", ReadGr, ct, C(new SqlParam("id", id)));
    public Task InsertReceiptAsync(GoodsReceiptDto r, decimal qty, decimal uc, CancellationToken ct)
        => db.ExecuteAsync("""
            INSERT INTO purchasing.goods_receipt (tenant_id, company_id, id, receipt_no, po_id, warehouse_id, item_id,
                quantity, unit_cost, receipt_date, status, created_by, posted_by, uom_id, base_uom_id, received_quantity,
                conversion_factor, quantity_scale, base_quantity_scale, uom_policy_version, po_line_id,
                receipt_document_id, document_line_no, functional_amount, inventory_account_id, grni_account_id, account_policy_version,
                item_code, item_name, uom_code, base_uom_code)
            VALUES (@tenant, @company, @id, @no, @po, @wh, @it, @q, @uc, @dt, @s, @cb, @pb, @uom, @base, @actual, @factor, @qs, @bs, @policy, @line,
                @document, @document_line, @functional, @inventory_account, @grni_account, @account_policy, @item_code, @item_name, @uom_code, @base_code)
            """, ct, C(new SqlParam("id", r.Id), new SqlParam("no", r.ReceiptNo), new SqlParam("po", r.PoId),
                new SqlParam("wh", r.WarehouseId), new SqlParam("it", r.ItemId), new SqlParam("q", qty), new SqlParam("uc", uc),
                new SqlParam("dt", r.ReceiptDate, NpgsqlDbType.Date), new SqlParam("s", r.Status), new SqlParam("cb", r.CreatedBy),
                new SqlParam("pb", r.PostedBy, NpgsqlDbType.Uuid), new SqlParam("uom", r.UomId, NpgsqlDbType.Uuid),
                new SqlParam("base", r.BaseUomId, NpgsqlDbType.Uuid), new SqlParam("actual", r.ReceivedQuantity is null ? null : PurReceiptDecimal(r.ReceivedQuantity), NpgsqlDbType.Numeric),
                new SqlParam("factor", r.ConversionFactor is null ? null : PurReceiptDecimal(r.ConversionFactor), NpgsqlDbType.Numeric),
                new SqlParam("qs", r.QuantityScale, NpgsqlDbType.Integer), new SqlParam("bs", r.BaseQuantityScale, NpgsqlDbType.Integer),
                new SqlParam("policy", r.UomPolicyVersion, NpgsqlDbType.Text), new SqlParam("line", r.PoLineId, NpgsqlDbType.Uuid),
                new SqlParam("document", r.ReceiptDocumentId, NpgsqlDbType.Uuid), new SqlParam("document_line", r.DocumentLineNo, NpgsqlDbType.Integer),
                new SqlParam("functional", r.FunctionalAmount is null ? null : PurReceiptDecimal(r.FunctionalAmount), NpgsqlDbType.Numeric),
                new SqlParam("inventory_account", r.InventoryAccountId, NpgsqlDbType.Uuid), new SqlParam("grni_account", r.GrniAccountId, NpgsqlDbType.Uuid),
                new SqlParam("account_policy", r.AccountPolicyVersion, NpgsqlDbType.Text), new SqlParam("item_code", r.ItemCode, NpgsqlDbType.Text),
                new SqlParam("item_name", r.ItemName, NpgsqlDbType.Text), new SqlParam("uom_code", r.UomCode, NpgsqlDbType.Text), new SqlParam("base_code", r.BaseUomCode, NpgsqlDbType.Text)));
    public async Task UpdateReceiptAsync(GoodsReceiptDto r, decimal returnedQty, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE purchasing.goods_receipt SET returned_qty = @rq, status = @s, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("rq", returnedQty), new SqlParam("s", r.Status))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static PurchaseOrderDto ReadPo(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.GetFieldValue<DateOnly>(10), r.GetInt64(11), r.GetString(12), r.GetGuid(13), r.GetNullableGuid(14), r.GetInt64(15));
    private static GoodsReceiptDto ReadGr(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), r.GetGuid(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetFieldValue<DateOnly>(8), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12))
    {
        UomId = r.GetNullableGuid(13),
        BaseUomId = r.GetNullableGuid(14),
        ReceivedQuantity = r.IsDBNull(15) ? null : DecimalText.Format(r.GetDecimal(15)),
        ConversionFactor = r.IsDBNull(16) ? null : DecimalText.Format(r.GetDecimal(16)),
        QuantityScale = r.IsDBNull(17) ? null : r.GetInt32(17),
        BaseQuantityScale = r.IsDBNull(18) ? null : r.GetInt32(18),
        UomPolicyVersion = r.IsDBNull(19) ? null : r.GetString(19),
        PoLineId = r.GetNullableGuid(20),
        ReceiptDocumentId = r.GetNullableGuid(21),
        DocumentLineNo = r.IsDBNull(22) ? null : r.GetInt32(22),
        FunctionalAmount = r.IsDBNull(23) ? null : DecimalText.Format(r.GetDecimal(23)),
        InventoryAccountId = r.GetNullableGuid(24),
        GrniAccountId = r.GetNullableGuid(25),
        AccountPolicyVersion = r.IsDBNull(26) ? null : r.GetString(26),
        ItemCode = r.IsDBNull(27) ? null : r.GetString(27),
        ItemName = r.IsDBNull(28) ? null : r.GetString(28),
        UomCode = r.IsDBNull(29) ? null : r.GetString(29),
        BaseUomCode = r.IsDBNull(30) ? null : r.GetString(30)
    };
    private static decimal PurReceiptDecimal(string value) => DecimalText.TryParse(value, 8, 20, out var parsed)
        ? parsed : throw new Erp.BuildingBlocks.Errors.ErpException(Erp.BuildingBlocks.Errors.PlatformErrors.InvalidField("quantity", "pur.input.invalid", "Invalid receipt snapshot."));
}
