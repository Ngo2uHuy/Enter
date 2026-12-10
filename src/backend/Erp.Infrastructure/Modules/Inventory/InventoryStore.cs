using System.Data.Common;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Inventory.Application;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Erp.Infrastructure.Modules.Inventory;

public sealed partial class InventoryStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IInventoryStore
{
    private const string BalSel = "SELECT warehouse_id, item_id, on_hand_qty, reserved_qty, in_transit_qty, total_value, moving_avg_cost, currency_code, row_version FROM inventory.stock_balance WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<StockBalanceDto>> ListBalancesAsync(Guid? whId, int limit, CancellationToken ct)
        => whId is { } w
            ? await db.QueryAsync(BalSel + "AND warehouse_id = @wh ORDER BY item_id LIMIT @lim", ReadBal, ct, C(new SqlParam("wh", w), new SqlParam("lim", limit))).ConfigureAwait(false)
            : await db.QueryAsync(BalSel + "ORDER BY warehouse_id, item_id LIMIT @lim", ReadBal, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);

    public async Task<StockBalanceDto?> GetBalanceAsync(Guid whId, Guid itemId, CancellationToken ct)
    {
        if (db.ReadOnlyTransaction)
            return await db.QuerySingleOrDefaultAsync(BalSel + "AND warehouse_id = @wh AND item_id = @item", ReadBal, ct,
                C(new SqlParam("wh", whId), new SqlParam("item", itemId))).ConfigureAwait(false);
        // All stock writers share this scoped key, including a first receipt where no balance row exists yet.
        var key = $"{scopes.Current.RequiredTenant.Value:D}/{scopes.Current.RequiredCompany.Value:D}/stock/{whId:D}/{itemId:D}";
        await db.ExecuteAsync("SELECT pg_advisory_xact_lock(hashtextextended(@key, 0))", ct,
            new SqlParam("key", key)).ConfigureAwait(false);
        return await db.QuerySingleOrDefaultAsync(BalSel + "AND warehouse_id = @wh AND item_id = @item FOR UPDATE", ReadBal, ct,
            C(new SqlParam("wh", whId), new SqlParam("item", itemId))).ConfigureAwait(false);
    }

    public Task UpsertBalanceAsync(Guid whId, Guid itemId, decimal onHand, decimal res, decimal transit, decimal val, decimal avg, string cur, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.stock_balance (tenant_id, company_id, warehouse_id, item_id, on_hand_qty, reserved_qty, in_transit_qty, total_value, moving_avg_cost, currency_code) VALUES (@tenant, @company, @wh, @item, @oh, @res, @tr, @val, @avg, @cur) ON CONFLICT (tenant_id, company_id, warehouse_id, item_id) DO UPDATE SET on_hand_qty = EXCLUDED.on_hand_qty, reserved_qty = EXCLUDED.reserved_qty, in_transit_qty = EXCLUDED.in_transit_qty, total_value = EXCLUDED.total_value, moving_avg_cost = EXCLUDED.moving_avg_cost, updated_at = now(), row_version = inventory.stock_balance.row_version + 1",
            ct, C(new SqlParam("wh", whId), new SqlParam("item", itemId), new SqlParam("oh", onHand), new SqlParam("res", res), new SqlParam("tr", transit), new SqlParam("val", val), new SqlParam("avg", avg), new SqlParam("cur", cur)));

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static StockBalanceDto ReadBal(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), DecimalText.Format(r.GetDecimal(2)), DecimalText.Format(r.GetDecimal(3)), DecimalText.Format(Math.Max(0m, r.GetDecimal(2) - r.GetDecimal(3))), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetInt64(8));
}

public static class InventoryInfrastructureModule
{
    public static IServiceCollection AddInventoryModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, InventoryPermissionModule>();
        services.AddScoped<IInventoryStore, InventoryStore>();
        services.AddScoped<IInventoryReceiptPort, InventoryReceiptAdapter>();
        services.AddScoped<InventoryStockService>();
        services.AddScoped<InventoryCostingService>();
        services.AddScoped<InventoryTransferService>();
        services.AddScoped<InventoryTransferDocService>();
        services.AddScoped<InventoryAdjustmentService>();
        services.AddScoped<InventoryCountService>();
        return services;
    }
}
