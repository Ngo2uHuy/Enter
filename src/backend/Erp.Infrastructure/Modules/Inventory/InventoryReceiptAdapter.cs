using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Inventory.Application;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Inventory;

public sealed class InventoryReceiptAdapter(ErpDbContext db, IExecutionScopeAccessor scopes,
    IInventoryStore store, IIdGenerator ids, IAuditWriter audit) : IInventoryReceiptPort
{
    public async Task<StockMovementDto> ReceiveAsync(InventoryReceiptRequest request, CancellationToken ct)
    {
        if (request.Quantity <= 0m || request.FunctionalValue <= 0m || request.FunctionalUnitCost < 0m)
            throw Conflict("pur.receipt.invalid_value", "Invalid stock receipt value.");
        var resources = await db.QueryAsync("""
            SELECT i.valuation_method FROM platform.warehouse w
            JOIN master.item i ON i.tenant_id = w.tenant_id AND i.id = @item
            WHERE w.tenant_id = @tenant AND w.company_id = @company AND w.id = @warehouse
              AND w.state = 'active' AND i.status = 'active' AND i.item_type <> 'service'
            """, r => r.GetString(0), ct, C(request)).ConfigureAwait(false);
        if (resources.Count != 1) throw Conflict("pur.receipt.stock_resource_invalid", "Warehouse must belong to this company and warehouse/item must be active stocked resources.");
        if (resources[0] is not ("moving_average" or "fifo"))
            throw Conflict("pur.receipt.costing_unsupported", "This receipt requires a supported perpetual costing policy.");

        // Acquire the shared stock-writer key before any row lock; absent balances must serialize as well.
        _ = await store.GetBalanceAsync(request.WarehouseId, request.ItemId, ct).ConfigureAwait(false);
        // Materialize an empty balance while holding the scoped writer key.
        await db.ExecuteAsync("""
            INSERT INTO inventory.stock_balance (tenant_id, company_id, warehouse_id, item_id, currency_code)
            VALUES (@tenant, @company, @warehouse, @item, @currency)
            ON CONFLICT (tenant_id, company_id, warehouse_id, item_id) DO NOTHING
            """, ct, C(request, new SqlParam("currency", request.FunctionalCurrency))).ConfigureAwait(false);
        var locked = await db.QueryAsync("""
            SELECT currency_code FROM inventory.stock_balance
            WHERE tenant_id = @tenant AND company_id = @company AND warehouse_id = @warehouse AND item_id = @item
            FOR UPDATE
            """, r => r.GetString(0), ct, C(request)).ConfigureAwait(false);
        if (locked.Single() != request.FunctionalCurrency)
            throw Conflict("pur.receipt.stock_currency_mismatch", "Stock valuation currency must match the primary ledger.");
        if (await store.FindMovementBySourceAsync("purchasing.goods_receipt", request.ReceiptId, 1, "receipt", ct).ConfigureAwait(false) is { } existing)
            return existing;
        var later = await db.QueryAsync("""
            SELECT id FROM inventory.stock_movement WHERE tenant_id = @tenant AND company_id = @company
              AND warehouse_id = @warehouse AND item_id = @item AND posting_date > @date LIMIT 1
            """, r => r.GetGuid(0), ct, C(request, new SqlParam("date", request.PostingDate, NpgsqlDbType.Date))).ConfigureAwait(false);
        if (later.Count != 0) throw Conflict("pur.receipt.recost_required", "Backdated receipt requires forward recosting before posting.");
        var balance = await store.GetBalanceAsync(request.WarehouseId, request.ItemId, ct).ConfigureAwait(false)
            ?? throw Conflict("pur.receipt.stock_balance_missing", "Stock balance is missing.");
        var oldQty = Dec(balance.OnHandQty);
        var oldValue = Dec(balance.TotalValue);
        if (oldQty < 0m || oldValue < 0m)
            throw Conflict("pur.receipt.recost_required", "Negative stock requires forward recosting before posting.");
        var (average, value) = InventoryCostingMath.ComputeMovingAverageReceipt(oldQty, oldValue,
            request.Quantity, request.FunctionalValue, request.FunctionalScale);
        var seq = await store.NextMovementSeqAsync(request.WarehouseId, request.ItemId, ct).ConfigureAwait(false);
        var movement = new StockMovementDto(ids.NewId(), request.PostingDate, seq, request.WarehouseId,
            request.ItemId, "receipt", "in", DecimalText.Format(request.Quantity), DecimalText.Format(request.FunctionalUnitCost),
            DecimalText.Format(request.FunctionalValue), request.FunctionalCurrency, "purchasing.goods_receipt", request.ReceiptId, 1, null, null);
        await store.InsertMovementAsync(movement, request.Quantity, request.FunctionalUnitCost, request.FunctionalValue, "receipt", ct).ConfigureAwait(false);
        await store.InsertLayerAsync(new(ids.NewId(), request.WarehouseId, request.ItemId, request.PostingDate, seq,
            null, movement.UnitCost, movement.Quantity, movement.Quantity, movement.TotalCost, movement.Id, 1),
            request.FunctionalUnitCost, request.Quantity, request.FunctionalValue, ct).ConfigureAwait(false);
        await store.UpsertBalanceAsync(request.WarehouseId, request.ItemId, oldQty + request.Quantity,
            Dec(balance.ReservedQty), Dec(balance.InTransitQty), value, RoundingPolicy.Default.Round(average, 8), request.FunctionalCurrency, ct).ConfigureAwait(false);
        await audit.WriteAsync(new AuditEntry("inv.movement.posted", "inv.movement", movement.Id,
            "INV-02", $"receipt/{request.ReceiptId:D}"), ct).ConfigureAwait(false);
        return movement;
    }

    public async Task<StockMovementDto> ReturnAsync(InventoryPurchaseReturnRequest request, CancellationToken ct)
    {
        if (request.Quantity <= 0m || request.FunctionalValue <= 0m || request.FunctionalUnitCost < 0m)
            throw Conflict("pur.return.invalid_value", "Invalid purchase return stock value.");
        if (await store.FindMovementBySourceAsync("purchasing.purchase_return", request.ReturnId, 1, "purchase_return", ct).ConfigureAwait(false) is { } existing)
            return existing;

        _ = await store.GetBalanceAsync(request.WarehouseId, request.ItemId, ct).ConfigureAwait(false);
        var locked = await db.QueryAsync("""
            SELECT currency_code FROM inventory.stock_balance
            WHERE tenant_id = @tenant AND company_id = @company AND warehouse_id = @warehouse AND item_id = @item
            FOR UPDATE
            """, r => r.GetString(0), ct, CR(request)).ConfigureAwait(false);
        if (locked.Count != 1) throw Conflict("pur.return.stock_balance_missing", "Stock balance is missing for purchase return.");
        if (locked[0] != request.FunctionalCurrency)
            throw Conflict("pur.return.stock_currency_mismatch", "Stock valuation currency must match the primary ledger.");

        var balance = await store.GetBalanceAsync(request.WarehouseId, request.ItemId, ct).ConfigureAwait(false)
            ?? throw Conflict("pur.return.stock_balance_missing", "Stock balance is missing.");
        var oldQty = Dec(balance.OnHandQty);
        var oldValue = Dec(balance.TotalValue);
        if (oldQty < request.Quantity)
            throw Conflict("pur.return.insufficient_stock", "Insufficient stock on hand for purchase return.");

        var nextQty = oldQty - request.Quantity;
        var nextValue = nextQty == 0m ? 0m : Math.Max(0m, oldValue - request.FunctionalValue);
        var nextAvg = nextQty == 0m ? 0m : RoundingPolicy.Default.Round(RoundingPolicy.Divide(nextValue, nextQty, "quantity"), 8);
        var seq = await store.NextMovementSeqAsync(request.WarehouseId, request.ItemId, ct).ConfigureAwait(false);
        var movement = new StockMovementDto(ids.NewId(), request.PostingDate, seq, request.WarehouseId,
            request.ItemId, "purchase_return", "out", DecimalText.Format(request.Quantity), DecimalText.Format(request.FunctionalUnitCost),
            DecimalText.Format(request.FunctionalValue), request.FunctionalCurrency, "purchasing.purchase_return", request.ReturnId, 1, null, null);
        await store.InsertMovementAsync(movement, request.Quantity, request.FunctionalUnitCost, request.FunctionalValue, "purchase_return", ct).ConfigureAwait(false);
        await store.UpsertBalanceAsync(request.WarehouseId, request.ItemId, nextQty,
            Dec(balance.ReservedQty), Dec(balance.InTransitQty), nextValue, nextAvg, request.FunctionalCurrency, ct).ConfigureAwait(false);
        await audit.WriteAsync(new AuditEntry("inv.movement.posted", "inv.movement", movement.Id,
            "INV-02", $"purchase_return/{request.ReturnId:D}"), ct).ConfigureAwait(false);
        return movement;
    }

    private SqlParam[] CR(InventoryPurchaseReturnRequest request, params SqlParam[] parameters) =>
        [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value),
            new("warehouse", request.WarehouseId), new("item", request.ItemId), .. parameters];

    private SqlParam[] C(InventoryReceiptRequest request, params SqlParam[] parameters) =>
        [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value),
            new("warehouse", request.WarehouseId), new("item", request.ItemId), .. parameters];
    private static decimal Dec(string? value) => DecimalText.TryParse(value, 8, 20, out var result)
        ? result : throw Conflict("pur.receipt.invalid_balance", "Stock balance contains an invalid decimal.");
    private static ErpException Conflict(string code, string message) => new(new ErpError(code, ErrorKind.Conflict, message));
}
