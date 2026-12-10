using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Inventory;

public sealed partial class InventoryStore
{
    private const string ResSel = "SELECT id, source_type, source_id, source_line_no, warehouse_id, item_id, reserved_qty, fulfilled_qty, status, expires_at, row_version FROM inventory.stock_reservation WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<StockReservationDto>> ListReservationsAsync(Guid? whId, int limit, CancellationToken ct)
        => await db.QueryAsync(ResSel + "AND (@wh::uuid IS NULL OR warehouse_id = @wh) ORDER BY created_at DESC LIMIT @lim", ReadRes, ct, C(new SqlParam("wh", whId, NpgsqlDbType.Uuid), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<StockReservationDto?> GetReservationAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(ResSel + "AND id = @id", ReadRes, ct, C(new SqlParam("id", id)));
    public Task<StockReservationDto?> FindReservationBySourceAsync(string st, Guid sid, long ln, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(ResSel + "AND source_type = @st AND source_id = @sid AND source_line_no = @ln", ReadRes, ct, C(new SqlParam("st", st), new SqlParam("sid", sid), new SqlParam("ln", ln)));
    public Task InsertReservationAsync(StockReservationDto r, decimal qty, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.stock_reservation (tenant_id, company_id, id, source_type, source_id, source_line_no, warehouse_id, item_id, reserved_qty, status, expires_at, created_by) VALUES (@tenant, @company, @id, @st, @sid, @ln, @wh, @it, @q, @s, @exp, @by)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("st", r.SourceType), new SqlParam("sid", r.SourceId), new SqlParam("ln", r.SourceLineNo), new SqlParam("wh", r.WarehouseId), new SqlParam("it", r.ItemId), new SqlParam("q", qty), new SqlParam("s", r.Status), new SqlParam("exp", r.ExpiresAt, NpgsqlDbType.TimestampTz), new SqlParam("by", scopes.Current.RequiredUser.Value)));
    public async Task UpdateReservationAsync(StockReservationDto r, decimal fulfilledQty, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE inventory.stock_reservation SET fulfilled_qty = @fq, status = @s, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("fq", fulfilledQty), new SqlParam("s", r.Status))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static StockReservationDto ReadRes(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetInt64(3), r.GetGuid(4), r.GetGuid(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetString(8), r.IsDBNull(9) ? null : r.GetFieldValue<DateTimeOffset>(9), r.GetInt64(10));
}
