using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Inventory;

public sealed partial class InventoryStore
{
    private const string LayerSel = "SELECT id, warehouse_id, item_id, posting_date, seq, lot_serial_ref, unit_cost, original_qty, remaining_qty, remaining_value, source_movement_id, row_version FROM inventory.cost_layer WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<CostLayerDto>> ListOpenLayersAsync(Guid whId, Guid itemId, CancellationToken ct)
        => await db.QueryAsync(LayerSel + "AND warehouse_id = @wh AND item_id = @it AND remaining_qty > 0 ORDER BY posting_date ASC, seq ASC", ReadLayer, ct, C(new SqlParam("wh", whId), new SqlParam("it", itemId))).ConfigureAwait(false);
    public Task InsertLayerAsync(CostLayerDto l, decimal uc, decimal qty, decimal val, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.cost_layer (tenant_id, company_id, id, warehouse_id, item_id, posting_date, seq, lot_serial_ref, unit_cost, original_qty, remaining_qty, remaining_value, source_movement_id) VALUES (@tenant, @company, @id, @wh, @it, @pd, @seq, @lot, @uc, @q, @q, @v, @sm)",
            ct, C(new SqlParam("id", l.Id), new SqlParam("wh", l.WarehouseId), new SqlParam("it", l.ItemId), new SqlParam("pd", l.PostingDate, NpgsqlDbType.Date), new SqlParam("seq", l.Seq), new SqlParam("lot", l.LotSerialRef), new SqlParam("uc", uc), new SqlParam("q", qty), new SqlParam("v", val), new SqlParam("sm", l.SourceMovementId)));
    public async Task UpdateLayerAsync(Guid id, long expectedVer, decimal remQty, decimal remVal, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE inventory.cost_layer SET remaining_qty = @rq, remaining_value = @rv, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", id), new SqlParam("ver", expectedVer), new SqlParam("rq", remQty), new SqlParam("rv", remVal))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static CostLayerDto ReadLayer(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetFieldValue<DateOnly>(3), r.GetInt64(4), r.GetNullableString(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), r.GetGuid(10), r.GetInt64(11));
}
