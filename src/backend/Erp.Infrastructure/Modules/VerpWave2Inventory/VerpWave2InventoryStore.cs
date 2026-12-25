using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Paging;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.VerpWave2Inventory.Application;
using Erp.Core.Modules.VerpWave2Inventory.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.VerpWave2Inventory;

public sealed class VerpWave2InventoryStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IVerpWave2InventoryStore
{
    public async Task<IReadOnlyList<ProductBomDto>> ListAllBomsAsync(CancellationToken ct)
    {
        var headers = await db.QueryAsync("SELECT id,bom_code,parent_item_code,version_no,base_output_qty,is_active,row_version FROM inventory.product_bom WHERE tenant_id=@tenant AND company_id=@company ORDER BY bom_code",
            r => (r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt32(3), DecimalText.Format(r.GetDecimal(4)), r.GetBoolean(5), r.GetInt64(6)), ct, C()).ConfigureAwait(false);
        var lines = await db.QueryAsync("SELECT bom_id,component_item_code,qty_per_base,scrap_rate_pct FROM inventory.product_bom_line WHERE tenant_id=@tenant AND company_id=@company ORDER BY component_item_code",
            r => (r.GetGuid(0), new BomLineDto(r.GetString(1), DecimalText.Format(r.GetDecimal(2)), DecimalText.Format(r.GetDecimal(3)))), ct, C()).ConfigureAwait(false);
        var map = lines.GroupBy(x => x.Item1).ToDictionary(g => g.Key, g => (IReadOnlyList<BomLineDto>)g.Select(x => x.Item2).ToList());
        return headers.Select(h => new ProductBomDto(h.Item1, h.Item2, h.Item3, h.Item4, h.Item5, h.Item6, map.GetValueOrDefault(h.Item1) ?? [], h.Item7)).ToList();
    }

    public async Task<PagedResult<ProductBomDto>> ListBomsAsync(PageRequest page, CancellationToken ct)
    {
        var headerPage = await db.QueryPageAsync(
            "SELECT id,bom_code,parent_item_code,version_no,base_output_qty,is_active,row_version,created_at FROM inventory.product_bom WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR bom_code ILIKE @q OR parent_item_code ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => ((r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt32(3), DecimalText.Format(r.GetDecimal(4)), r.GetBoolean(5), r.GetInt64(6)), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(7), r.GetGuid(0))),
            page, ct, P(page)).ConfigureAwait(false);
        if (headerPage.Items.Count == 0) return new PagedResult<ProductBomDto>([], null);
        var lines = await db.QueryAsync("SELECT bom_id,component_item_code,qty_per_base,scrap_rate_pct FROM inventory.product_bom_line WHERE tenant_id=@tenant AND company_id=@company ORDER BY component_item_code",
            r => (r.GetGuid(0), new BomLineDto(r.GetString(1), DecimalText.Format(r.GetDecimal(2)), DecimalText.Format(r.GetDecimal(3)))), ct, C()).ConfigureAwait(false);
        var map = lines.GroupBy(x => x.Item1).ToDictionary(g => g.Key, g => (IReadOnlyList<BomLineDto>)g.Select(x => x.Item2).ToList());
        var items = headerPage.Items.Select(h => new ProductBomDto(h.Item1, h.Item2, h.Item3, h.Item4, h.Item5, h.Item6, map.GetValueOrDefault(h.Item1) ?? [], h.Item7)).ToList();
        return new PagedResult<ProductBomDto>(items, headerPage.NextCursor);
    }

    public async Task InsertBomAsync(ProductBomDto d, decimal baseQty, IReadOnlyList<(string Comp, decimal Qty, decimal Scrap)> lines, Guid actor, CancellationToken ct)
    {
        await db.ExecuteAsync("INSERT INTO inventory.product_bom (tenant_id,company_id,id,bom_code,parent_item_code,version_no,base_output_qty,is_active,created_by) VALUES (@tenant,@company,@id,@bc,@pi,1,@bq,true,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("bc", d.BomCode), new SqlParam("pi", d.ParentItemCode), new SqlParam("bq", baseQty, NpgsqlDbType.Numeric), new SqlParam("by", actor))).ConfigureAwait(false);
        foreach (var l in lines)
        {
            await db.ExecuteAsync("INSERT INTO inventory.product_bom_line (tenant_id,company_id,id,bom_id,component_item_code,qty_per_base,scrap_rate_pct) VALUES (@tenant,@company,@lid,@bid,@comp,@q,@s)",
                ct, C(new SqlParam("lid", Guid.CreateVersion7()), new SqlParam("bid", d.Id), new SqlParam("comp", l.Comp), new SqlParam("q", l.Qty, NpgsqlDbType.Numeric), new SqlParam("s", l.Scrap, NpgsqlDbType.Numeric))).ConfigureAwait(false);
        }
    }

    public Task<PagedResult<StockRequirementDto>> ListStockRequirementsAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync("SELECT id,req_no,req_kind,warehouse_code,item_code,requested_qty,fulfilled_qty,status,created_by,approved_by,row_version,created_at FROM inventory.stock_requirement WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR req_no ILIKE @q OR item_code ILIKE @q OR warehouse_code ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadReq(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(11), r.GetGuid(0))), page, ct, P(page));

    public Task<StockRequirementDto?> GetStockRequirementAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,req_no,req_kind,warehouse_code,item_code,requested_qty,fulfilled_qty,status,created_by,approved_by,row_version FROM inventory.stock_requirement WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadReq, ct, C(new SqlParam("id", id)));

    public Task InsertStockRequirementAsync(StockRequirementDto d, decimal qty, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.stock_requirement (tenant_id,company_id,id,req_no,req_kind,warehouse_code,item_code,requested_qty,fulfilled_qty,status,created_by) VALUES (@tenant,@company,@id,@no,@rk,@wh,@it,@q,0,'draft',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.ReqNo), new SqlParam("rk", d.ReqKind), new SqlParam("wh", d.WarehouseCode), new SqlParam("it", d.ItemCode), new SqlParam("q", qty, NpgsqlDbType.Numeric), new SqlParam("by", d.CreatedBy)));

    public async Task UpdateStockRequirementAsync(Guid id, string status, Guid approvedBy, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE inventory.stock_requirement SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status), new SqlParam("ab", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task FulfillStockRequirementAsync(Guid id, decimal fulfilledQty, string status, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE inventory.stock_requirement SET fulfilled_qty=@fq,status=@st,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("fq", fulfilledQty, NpgsqlDbType.Numeric), new SqlParam("st", status))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<PagedResult<WarehouseZoneBinDto>> ListZoneBinsAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync("SELECT id,warehouse_code,zone_code,aisle_code,rack_code,bin_code,max_capacity_qty,is_active,row_version,created_at FROM inventory.warehouse_zone_bin WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR warehouse_code ILIKE @q OR zone_code ILIKE @q OR bin_code ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (new WarehouseZoneBinDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), r.GetBoolean(7), r.GetInt64(8)), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(9), r.GetGuid(0))), page, ct, P(page));

    public Task InsertZoneBinAsync(WarehouseZoneBinDto d, decimal cap, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.warehouse_zone_bin (tenant_id,company_id,id,warehouse_code,zone_code,aisle_code,rack_code,bin_code,max_capacity_qty,is_active,created_by) VALUES (@tenant,@company,@id,@wh,@z,@a,@r,@b,@cap,true,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("wh", d.WarehouseCode), new SqlParam("z", d.ZoneCode), new SqlParam("a", d.AisleCode), new SqlParam("r", d.RackCode), new SqlParam("b", d.BinCode), new SqlParam("cap", cap, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public Task<PagedResult<StockTakePeriodDto>> ListStockTakesAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync("SELECT id,take_no,period_ym,warehouse_code,zone_code,item_code,book_qty,counted_qty,variance_qty,status,created_by,accounting_confirmed_by,row_version,created_at FROM inventory.stock_take_period WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR take_no ILIKE @q OR item_code ILIKE @q OR period_ym ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadTake(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(13), r.GetGuid(0))), page, ct, P(page));

    public Task<StockTakePeriodDto?> GetStockTakeAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,take_no,period_ym,warehouse_code,zone_code,item_code,book_qty,counted_qty,variance_qty,status,created_by,accounting_confirmed_by,row_version FROM inventory.stock_take_period WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadTake, ct, C(new SqlParam("id", id)));

    public Task InsertStockTakeAsync(StockTakePeriodDto d, decimal bq, decimal cq, decimal vq, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.stock_take_period (tenant_id,company_id,id,take_no,period_ym,warehouse_code,zone_code,item_code,book_qty,counted_qty,variance_qty,status,created_by) VALUES (@tenant,@company,@id,@no,@ym,@wh,@z,@it,@bq,@cq,@vq,'submitted',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.TakeNo), new SqlParam("ym", d.PeriodYm), new SqlParam("wh", d.WarehouseCode), new SqlParam("z", d.ZoneCode), new SqlParam("it", d.ItemCode), new SqlParam("bq", bq, NpgsqlDbType.Numeric), new SqlParam("cq", cq, NpgsqlDbType.Numeric), new SqlParam("vq", vq, NpgsqlDbType.Numeric), new SqlParam("by", d.CreatedBy)));

    public async Task UpdateStockTakeAsync(Guid id, string status, Guid confirmedBy, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE inventory.stock_take_period SET status=@st,accounting_confirmed_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status), new SqlParam("ab", confirmedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static StockRequirementDto ReadReq(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetGuid(8), r.IsDBNull(9) ? null : r.GetGuid(9), r.GetInt64(10));
    private static StockTakePeriodDto ReadTake(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.GetGuid(10), r.IsDBNull(11) ? null : r.GetGuid(11), r.GetInt64(12));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
    private SqlParam[] P(PageRequest page, params SqlParam[] extra) { var (ts, id) = KeysetCursor.DecodeTimeId(page.Cursor); return C([SqlParam.Timestamp("c_ts", ts), SqlParam.Uuid("c_id", id), SqlParam.Text("q", page.SearchPrefixPattern), .. extra]); }
}

public static class VerpWave2InventoryInfrastructureModule
{
    public static IServiceCollection AddVerpWave2InventorySuite(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, VerpWave2InventoryPermissionModule>();
        services.AddScoped<IVerpWave2InventoryStore, VerpWave2InventoryStore>();
        services.AddScoped<VerpWave2InventoryService>();
        services.AddScoped<Erp.Core.Modules.McpIntegration.Contracts.IMcpToolProvider, VerpWave2InventoryMcpToolProvider>();
        return services;
    }
}
