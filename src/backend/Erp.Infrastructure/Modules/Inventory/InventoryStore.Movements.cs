using System.Data.Common;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Inventory;

public sealed partial class InventoryStore
{
    private const string MovSel = "SELECT id, posting_date, seq, warehouse_id, item_id, movement_type, direction, quantity, unit_cost, total_cost, currency_code, source_type, source_id, source_line_no, lot_serial_ref, reversal_of_id FROM inventory.stock_movement WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<StockMovementDto>> ListMovementsAsync(Guid? whId, Guid? itemId, int limit, CancellationToken ct)
        => await db.QueryAsync(MovSel + "AND (@wh::uuid IS NULL OR warehouse_id = @wh) AND (@it::uuid IS NULL OR item_id = @it) ORDER BY posting_date DESC, seq DESC LIMIT @lim",
            ReadMov, ct, C(new SqlParam("wh", whId, NpgsqlDbType.Uuid), new SqlParam("it", itemId, NpgsqlDbType.Uuid), new SqlParam("lim", limit))).ConfigureAwait(false);

    public async Task<StockMovementDto?> FindMovementBySourceAsync(string srcType, Guid srcId, long lineNo, string purpose, CancellationToken ct)
    {
        var reg = await db.QuerySingleOrDefaultAsync("SELECT movement_id, posting_date FROM inventory.movement_source_registry WHERE tenant_id = @tenant AND company_id = @company AND source_type = @st AND source_id = @sid AND source_line_no = @ln AND movement_purpose = @p",
            r => (r.GetGuid(0), r.GetFieldValue<DateOnly>(1)), ct, C(new SqlParam("st", srcType), new SqlParam("sid", srcId), new SqlParam("ln", lineNo), new SqlParam("p", purpose))).ConfigureAwait(false);
        return reg == default ? null : await db.QuerySingleOrDefaultAsync(MovSel + "AND posting_date = @pd AND id = @id", ReadMov, ct, C(new SqlParam("pd", reg.Item2, NpgsqlDbType.Date), new SqlParam("id", reg.Item1))).ConfigureAwait(false);
    }

    public Task<long> NextMovementSeqAsync(Guid whId, Guid itemId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT COALESCE(MAX(seq), 0) + 1 FROM inventory.stock_movement WHERE tenant_id = @tenant AND company_id = @company AND warehouse_id = @wh AND item_id = @it",
            r => r.GetInt64(0), ct, C(new SqlParam("wh", whId), new SqlParam("it", itemId)));

    public async Task InsertMovementAsync(StockMovementDto m, decimal qty, decimal uc, decimal tc, string purpose, CancellationToken ct)
    {
        await db.ExecuteAsync("INSERT INTO inventory.stock_movement (tenant_id, company_id, posting_date, id, seq, warehouse_id, item_id, movement_type, direction, quantity, unit_cost, total_cost, currency_code, source_type, source_id, source_line_no, lot_serial_ref, reversal_of_id, created_by) VALUES (@tenant, @company, @pd, @id, @seq, @wh, @it, @mt, @dir, @q, @uc, @tc, @cur, @st, @sid, @ln, @lot, @rev, @by)",
            ct, C(new SqlParam("pd", m.PostingDate, NpgsqlDbType.Date), new SqlParam("id", m.Id), new SqlParam("seq", m.Seq), new SqlParam("wh", m.WarehouseId), new SqlParam("it", m.ItemId), new SqlParam("mt", m.MovementType), new SqlParam("dir", m.Direction), new SqlParam("q", qty), new SqlParam("uc", uc), new SqlParam("tc", tc), new SqlParam("cur", m.CurrencyCode), new SqlParam("st", m.SourceType), new SqlParam("sid", m.SourceId), new SqlParam("ln", m.SourceLineNo), new SqlParam("lot", m.LotSerialRef), new SqlParam("rev", m.ReversalOfId, NpgsqlDbType.Uuid), new SqlParam("by", scopes.Current.RequiredUser.Value))).ConfigureAwait(false);
        await db.ExecuteAsync("INSERT INTO inventory.movement_source_registry (tenant_id, company_id, source_type, source_id, source_line_no, movement_purpose, movement_id, posting_date) VALUES (@tenant, @company, @st, @sid, @ln, @p, @mid, @pd)",
            ct, C(new SqlParam("st", m.SourceType), new SqlParam("sid", m.SourceId), new SqlParam("ln", m.SourceLineNo), new SqlParam("p", purpose), new SqlParam("mid", m.Id), new SqlParam("pd", m.PostingDate, NpgsqlDbType.Date))).ConfigureAwait(false);
    }

    private static StockMovementDto ReadMov(DbDataReader r) => new(r.GetGuid(0), r.GetFieldValue<DateOnly>(1), r.GetInt64(2), r.GetGuid(3), r.GetGuid(4), r.GetString(5), r.GetString(6), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), r.GetString(10), r.GetString(11), r.GetGuid(12), r.GetInt64(13), r.GetNullableString(14), r.GetNullableGuid(15));
}
