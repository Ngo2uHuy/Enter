using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Inventory;

public sealed partial class InventoryStore
{
    private const string TrfSel = "SELECT id, transfer_no, from_warehouse_id, to_warehouse_id, item_id, quantity, unit_cost, transfer_date, status, created_by, shipped_by, received_by, row_version FROM inventory.stock_transfer WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<StockTransferDto>> ListTransfersAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(TrfSel + "ORDER BY created_at DESC LIMIT @lim", ReadTrf, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<StockTransferDto?> GetTransferAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(TrfSel + "AND id = @id", ReadTrf, ct, C(new SqlParam("id", id)));
    public Task InsertTransferAsync(StockTransferDto t, decimal qty, decimal uc, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.stock_transfer (tenant_id, company_id, id, transfer_no, from_warehouse_id, to_warehouse_id, item_id, quantity, unit_cost, transfer_date, status, created_by) VALUES (@tenant, @company, @id, @no, @fw, @tw, @it, @q, @uc, @dt, 'draft', @by)",
            ct, C(new SqlParam("id", t.Id), new SqlParam("no", t.TransferNo), new SqlParam("fw", t.FromWarehouseId), new SqlParam("tw", t.ToWarehouseId), new SqlParam("it", t.ItemId), new SqlParam("q", qty), new SqlParam("uc", uc), new SqlParam("dt", t.TransferDate, NpgsqlDbType.Date), new SqlParam("by", t.CreatedBy)));
    public async Task UpdateTransferAsync(StockTransferDto t, CancellationToken ct)
    {
        var uc = DecimalText.TryParse(t.UnitCost, 8, 20, out var u) ? u : 0m;
        var n = await db.ExecuteAsync("UPDATE inventory.stock_transfer SET status = @s, unit_cost = @uc, shipped_by = @sb, received_by = @rb, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", t.Id), new SqlParam("ver", t.Version), new SqlParam("s", t.Status), new SqlParam("uc", uc), new SqlParam("sb", t.ShippedBy, NpgsqlDbType.Uuid), new SqlParam("rb", t.ReceivedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private const string DocSel = "SELECT id, transfer_id, series_code, document_no, request_ref, transport_info, status, created_by, issued_by, row_version FROM inventory.transfer_document WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<TransferDocumentDto>> ListTransferDocsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(DocSel + "ORDER BY created_at DESC LIMIT @lim", ReadDoc, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<TransferDocumentDto?> GetTransferDocAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(DocSel + "AND id = @id", ReadDoc, ct, C(new SqlParam("id", id)));
    public Task<TransferDocumentDto?> FindTransferDocByRefAsync(string reqRef, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(DocSel + "AND request_ref = @rr", ReadDoc, ct, C(new SqlParam("rr", reqRef)));
    public Task InsertTransferDocAsync(TransferDocumentDto d, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.transfer_document (tenant_id, company_id, id, transfer_id, series_code, document_no, request_ref, transport_info, status, created_by, issued_by, issued_at) VALUES (@tenant, @company, @id, @tid, @ser, @no, @rr, @ti, @s, @cb, @ib, now())",
            ct, C(new SqlParam("id", d.Id), new SqlParam("tid", d.TransferId), new SqlParam("ser", d.SeriesCode), new SqlParam("no", d.DocumentNo), new SqlParam("rr", d.RequestRef), new SqlParam("ti", d.TransportInfo), new SqlParam("s", d.Status), new SqlParam("cb", d.CreatedBy), new SqlParam("ib", d.IssuedBy, NpgsqlDbType.Uuid)));
    public async Task UpdateTransferDocAsync(TransferDocumentDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE inventory.transfer_document SET status = @s, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("s", d.Status))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static StockTransferDto ReadTrf(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), r.GetGuid(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetFieldValue<DateOnly>(7), r.GetString(8), r.GetGuid(9), r.GetNullableGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
    private static TransferDocumentDto ReadDoc(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetNullableString(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetGuid(7), r.GetNullableGuid(8), r.GetInt64(9));
}
