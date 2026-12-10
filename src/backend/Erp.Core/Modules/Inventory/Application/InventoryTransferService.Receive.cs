using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Platform.Audit;

namespace Erp.Core.Modules.Inventory.Application;

public sealed partial class InventoryTransferService
{
    public Task<StockTransferDto> ReceiveAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        InvUtil.RequireCompany(scopes);
        await perms.RequireAsync(InventoryPermissions.TransferReceive, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetTransferAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("stock transfer"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.Status != "in_transit") throw new ErpException(new ErpError("inv.transfer.not_in_transit", ErrorKind.Conflict, "Must be in_transit."));
        if (cur.ShippedBy == actor) throw InvUtil.Sod("Receiver must differ from shipper (INV-03).");
        var qty = InvUtil.Dec(cur.Quantity); var val = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(qty, InvUtil.Dec(cur.UnitCost), "quantity"), 0);
        // ARCH-TXN-05: acquire both stock keys in canonical order before changing either balance.
        var balances = new Dictionary<Guid, StockBalanceDto?>();
        foreach (var warehouse in new[] { cur.FromWarehouseId, cur.ToWarehouseId }.Order())
            balances[warehouse] = await store.GetBalanceAsync(warehouse, cur.ItemId, ct).ConfigureAwait(false);
        var src = balances[cur.FromWarehouseId];
        if (src is not null) await store.UpsertBalanceAsync(cur.FromWarehouseId, cur.ItemId, InvUtil.Dec(src.OnHandQty), InvUtil.Dec(src.ReservedQty), Math.Max(0m, InvUtil.Dec(src.InTransitQty) - qty), InvUtil.Dec(src.TotalValue), InvUtil.Dec(src.MovingAvgCost), src.CurrencyCode, ct).ConfigureAwait(false);
        var dst = balances[cur.ToWarehouseId];
        var (dstAvg, dstVal) = InventoryCostingMath.ComputeMovingAverageReceipt(InvUtil.Dec(dst?.OnHandQty), InvUtil.Dec(dst?.TotalValue), qty, val, 0);
        await store.UpsertBalanceAsync(cur.ToWarehouseId, cur.ItemId, InvUtil.Dec(dst?.OnHandQty) + qty, InvUtil.Dec(dst?.ReservedQty), InvUtil.Dec(dst?.InTransitQty), dstVal, dstAvg, dst?.CurrencyCode ?? "VND", ct).ConfigureAwait(false);
        var next = cur with { Status = "received", ReceivedBy = actor };
        await store.UpdateTransferAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetTransferAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("inv.transfer.received", "inv.transfer", id, "INV-03", cur.TransferNo), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "inv.transfer", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);
}
