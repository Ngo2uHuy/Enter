using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.MasterData.Application;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.MasterData;

public sealed class ItemUomStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IItemUomStore
{
    public async Task<IReadOnlyList<UomDto>> ListUomsAsync(string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, code, name, category, decimal_precision, status, row_version FROM master.uom WHERE tenant_id = @tenant AND (@after::text IS NULL OR code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY code COLLATE \"C\" LIMIT @limit",
            ReadUom, ct, T(SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<UomDto?> GetUomAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, code, name, category, decimal_precision, status, row_version FROM master.uom WHERE tenant_id = @tenant AND id = @id", ReadUom, ct, T(new SqlParam("id", id)));

    public Task InsertUomAsync(UomDto u, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO master.uom (tenant_id, id, code, name, category, decimal_precision, status) VALUES (@tenant, @id, @code, @name, @cat, @prec, @st)",
            ct, T(new SqlParam("id", u.Id), new SqlParam("code", u.Code), new SqlParam("name", u.Name), new SqlParam("cat", u.Category), new SqlParam("prec", (long)u.DecimalPrecision), new SqlParam("st", u.Status)));

    private const string ItemSelect = "SELECT i.id, i.sku, i.name, i.item_type, i.category_code, i.base_uom_id, u.code, i.valuation_method, i.default_inventory_role, i.default_revenue_role, i.default_cogs_role, i.status, i.row_version FROM master.item i JOIN master.uom u ON u.tenant_id = i.tenant_id AND u.id = i.base_uom_id WHERE i.tenant_id = @tenant ";

    public async Task<IReadOnlyList<ItemDto>> ListItemsAsync(string? afterSku, int limit, CancellationToken ct)
        => await db.QueryAsync(ItemSelect + "AND (@after::text IS NULL OR i.sku COLLATE \"C\" > @after COLLATE \"C\") ORDER BY i.sku COLLATE \"C\" LIMIT @limit",
            ReadItem, ct, T(SqlParam.Text("after", afterSku), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<ItemDto?> GetItemAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(ItemSelect + "AND i.id = @id", ReadItem, ct, T(new SqlParam("id", id)));

    public Task InsertItemAsync(ItemDto i, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO master.item (tenant_id, id, sku, name, item_type, category_code, base_uom_id, valuation_method, default_inventory_role, default_revenue_role, default_cogs_role, status) VALUES (@tenant, @id, @sku, @name, @type, @cat, @uom, @val, @inv, @rev, @cogs, @st)",
            ct, T(new SqlParam("id", i.Id), new SqlParam("sku", i.Sku), new SqlParam("name", i.Name), new SqlParam("type", i.ItemType), SqlParam.Text("cat", i.CategoryCode),
                new SqlParam("uom", i.BaseUomId), new SqlParam("val", i.ValuationMethod), SqlParam.Text("inv", i.DefaultInventoryRole), SqlParam.Text("rev", i.DefaultRevenueRole), SqlParam.Text("cogs", i.DefaultCogsRole), new SqlParam("st", i.Status)));

    public async Task UpdateItemAsync(ItemDto i, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync("UPDATE master.item SET sku = @sku, name = @name, item_type = @type, category_code = @cat, base_uom_id = @uom, valuation_method = @val, default_inventory_role = @inv, default_revenue_role = @rev, default_cogs_role = @cogs, status = @st, updated_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND id = @id AND row_version = @ver",
            ct, T(new SqlParam("id", i.Id), new SqlParam("ver", i.Version), new SqlParam("sku", i.Sku), new SqlParam("name", i.Name), new SqlParam("type", i.ItemType), SqlParam.Text("cat", i.CategoryCode),
                new SqlParam("uom", i.BaseUomId), new SqlParam("val", i.ValuationMethod), SqlParam.Text("inv", i.DefaultInventoryRole), SqlParam.Text("rev", i.DefaultRevenueRole), SqlParam.Text("cogs", i.DefaultCogsRole), new SqlParam("st", i.Status))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ItemUomConversionDto>> ListConversionsAsync(Guid itemId, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT c.id, c.item_id, c.from_uom_id, f.code, c.to_uom_id, t.code, c.factor, c.rounding_scale, c.status, c.row_version "
            + "FROM master.item_uom_conversion c JOIN master.uom f ON f.tenant_id = c.tenant_id AND f.id = c.from_uom_id "
            + "JOIN master.uom t ON t.tenant_id = c.tenant_id AND t.id = c.to_uom_id WHERE c.tenant_id = @tenant AND c.item_id = @item ORDER BY f.code LIMIT 50",
            r => new ItemUomConversionDto(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), r.GetGuid(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), (int)r.GetInt64(7), r.GetString(8), r.GetInt64(9)),
            ct, T(new SqlParam("item", itemId))).ConfigureAwait(false);

    public Task InsertConversionAsync(ItemUomConversionDto c, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO master.item_uom_conversion (tenant_id, id, item_id, from_uom_id, to_uom_id, factor, rounding_scale, status) VALUES (@tenant, @id, @item, @from, @to, @fac, @sc, 'active')",
            ct, T(new SqlParam("id", c.Id), new SqlParam("item", c.ItemId), new SqlParam("from", c.FromUomId), new SqlParam("to", c.ToUomId),
                new SqlParam("fac", DecimalText.Parse(c.Factor, "factor", 8, 20)), new SqlParam("sc", (long)c.RoundingScale)));

    private SqlParam[] T(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    private static UomDto ReadUom(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), (int)r.GetInt64(4), r.GetString(5), r.GetInt64(6));
    private static ItemDto ReadItem(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetNullableString(4), r.GetGuid(5), r.GetString(6), r.GetString(7), r.GetNullableString(8), r.GetNullableString(9), r.GetNullableString(10), r.GetString(11), r.GetInt64(12));
}
