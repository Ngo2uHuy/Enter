using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Inventory;

public sealed partial class InventoryStore
{
    private const string AdjSel = "SELECT id, warehouse_id, item_id, adjustment_date, quantity_delta, unit_cost, value_delta, reason_code, reason, status, journal_id, created_by, approved_by, posted_by, row_version FROM inventory.stock_adjustment WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<StockAdjustmentDto>> ListAdjustmentsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(AdjSel + "ORDER BY created_at DESC LIMIT @lim", ReadAdj, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<StockAdjustmentDto?> GetAdjustmentAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(AdjSel + "AND id = @id", ReadAdj, ct, C(new SqlParam("id", id)));
    public Task InsertAdjustmentAsync(StockAdjustmentDto a, decimal qd, decimal uc, decimal vd, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.stock_adjustment (tenant_id, company_id, id, warehouse_id, item_id, adjustment_date, quantity_delta, unit_cost, value_delta, reason_code, reason, status, created_by) VALUES (@tenant, @company, @id, @wh, @it, @dt, @qd, @uc, @vd, @rc, @rs, 'draft', @by)",
            ct, C(new SqlParam("id", a.Id), new SqlParam("wh", a.WarehouseId), new SqlParam("it", a.ItemId), new SqlParam("dt", a.AdjustmentDate, NpgsqlDbType.Date), new SqlParam("qd", qd), new SqlParam("uc", uc), new SqlParam("vd", vd), new SqlParam("rc", a.ReasonCode), new SqlParam("rs", a.Reason), new SqlParam("by", a.CreatedBy)));
    public async Task UpdateAdjustmentAsync(StockAdjustmentDto a, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE inventory.stock_adjustment SET status = @s, approved_by = @ab, posted_by = @pb, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", a.Id), new SqlParam("ver", a.Version), new SqlParam("s", a.Status), new SqlParam("ab", a.ApprovedBy, NpgsqlDbType.Uuid), new SqlParam("pb", a.PostedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private const string CntSel = "SELECT id, warehouse_id, item_id, count_date, freeze_at, system_qty, counted_qty, variance_qty, unit_cost, status, created_by, counted_by, approved_by, posted_by, row_version FROM inventory.physical_count WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<PhysicalCountDto>> ListCountsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(CntSel + "ORDER BY created_at DESC LIMIT @lim", ReadCnt, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<PhysicalCountDto?> GetCountAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(CntSel + "AND id = @id", ReadCnt, ct, C(new SqlParam("id", id)));
    public Task InsertCountAsync(PhysicalCountDto c, decimal sys, decimal uc, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.physical_count (tenant_id, company_id, id, warehouse_id, item_id, count_date, freeze_at, system_qty, unit_cost, status, created_by) VALUES (@tenant, @company, @id, @wh, @it, @dt, @fr, @sys, @uc, @s, @by)",
            ct, C(new SqlParam("id", c.Id), new SqlParam("wh", c.WarehouseId), new SqlParam("it", c.ItemId), new SqlParam("dt", c.CountDate, NpgsqlDbType.Date), new SqlParam("fr", c.FreezeAt, NpgsqlDbType.TimestampTz), new SqlParam("sys", sys), new SqlParam("uc", uc), new SqlParam("s", c.Status), new SqlParam("by", c.CreatedBy)));
    public async Task UpdateCountAsync(PhysicalCountDto c, decimal sys, decimal? counted, decimal? variance, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE inventory.physical_count SET system_qty = @sys, counted_qty = @cq, variance_qty = @vq, status = @s, counted_by = @cb, approved_by = @ab, posted_by = @pb, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", c.Id), new SqlParam("ver", c.Version), new SqlParam("sys", sys), new SqlParam("cq", counted, NpgsqlDbType.Numeric), new SqlParam("vq", variance, NpgsqlDbType.Numeric), new SqlParam("s", c.Status), new SqlParam("cb", c.CountedBy, NpgsqlDbType.Uuid), new SqlParam("ab", c.ApprovedBy, NpgsqlDbType.Uuid), new SqlParam("pb", c.PostedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static StockAdjustmentDto ReadAdj(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetFieldValue<DateOnly>(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetString(8), r.GetString(9), r.GetNullableGuid(10), r.GetGuid(11), r.GetNullableGuid(12), r.GetNullableGuid(13), r.GetInt64(14));
    private static PhysicalCountDto ReadCnt(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetFieldValue<DateOnly>(3), r.IsDBNull(4) ? null : r.GetFieldValue<DateTimeOffset>(4), DecimalText.Format(r.GetDecimal(5)), r.IsDBNull(6) ? null : DecimalText.Format(r.GetDecimal(6)), r.IsDBNull(7) ? null : DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetNullableGuid(12), r.GetNullableGuid(13), r.GetInt64(14));
}
