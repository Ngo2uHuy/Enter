using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Inventory.Application;

[Capability("INV-01")]
[Capability("INV-02")]
public sealed class InventoryStockService(ITransactionRunner tx, IInventoryStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<StockBalanceDto>> ListBalancesAsync(Guid? whId, int limit, CancellationToken ct)
        => tx.ReadAsync(async c =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(InventoryPermissions.StockView, c).ConfigureAwait(false);
            var items = await store.ListBalancesAsync(whId, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false);
            return await perms.HasAsync(InventoryPermissions.StockViewValue, c).ConfigureAwait(false)
                ? items : items.Select(b => b with { TotalValue = null, MovingAvgCost = null }).ToList();
        }, ct);

    public Task<IReadOnlyList<StockMovementDto>> ListMovementsAsync(Guid? whId, Guid? itemId, int limit, CancellationToken ct)
        => tx.ReadAsync(async c =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(InventoryPermissions.MovementView, c).ConfigureAwait(false);
            return await store.ListMovementsAsync(whId, itemId, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false);
        }, ct);

    public Task<StockMovementDto> PostMovementAsync(DateOnly date, Guid whId, Guid itemId, string type, string dir, string qtyT, string ucT, string cur, string srcType, Guid srcId, long lineNo, string? lot, string method, CancellationToken cancellationToken)
    {
        if (whId == Guid.Empty || itemId == Guid.Empty || srcId == Guid.Empty || lineNo <= 0 || dir is not ("in" or "out")) throw InvUtil.Bad("warehouseId", "Invalid.");
        if (!DecimalText.TryParse(qtyT, 8, 20, out var qty) || qty <= 0m || !DecimalText.TryParse(ucT, 8, 20, out var uc) || uc < 0m) throw InvUtil.Bad("quantity", "Invalid.");
        var st = InvUtil.Txt(srcType, "sourceType", 64); var mt = InvUtil.Txt(type, "movementType", 32); var cc = InvUtil.Txt(cur, "currencyCode", 3).ToUpperInvariant();
        return tx.ExecuteAsync(async ct =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(InventoryPermissions.MovementPost, ct).ConfigureAwait(false);
            if (await store.FindMovementBySourceAsync(st, srcId, lineNo, mt, ct).ConfigureAwait(false) is { } ex) return ex;
            var bal = await store.GetBalanceAsync(whId, itemId, ct).ConfigureAwait(false);
            var oh = InvUtil.Dec(bal?.OnHandQty); var res = InvUtil.Dec(bal?.ReservedQty); var tr = InvUtil.Dec(bal?.InTransitQty); var val = InvUtil.Dec(bal?.TotalValue);
            var seq = await store.NextMovementSeqAsync(whId, itemId, ct).ConfigureAwait(false);
            var movId = ids.NewId();
            decimal tc, nextOh, nextVal, nextAvg;
            if (dir == "in")
            {
                tc = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(qty, uc, "quantity"), 0);
                (nextAvg, nextVal) = InventoryCostingMath.ComputeMovingAverageReceipt(oh, val, qty, tc, 0);
                nextOh = oh + qty;
                await store.InsertLayerAsync(new CostLayerDto(ids.NewId(), whId, itemId, date, seq, lot?.Trim(), DecimalText.Format(uc), DecimalText.Format(qty), DecimalText.Format(qty), DecimalText.Format(tc), movId, 1), uc, qty, tc, ct).ConfigureAwait(false);
            }
            else
            {
                if (oh - res < qty) throw new ErpException(new ErpError("inv.stock.insufficient", ErrorKind.Conflict, "Insufficient available stock (Q2)."));
                if (method == "fifo")
                {
                    var layers = await store.ListOpenLayersAsync(whId, itemId, ct).ConfigureAwait(false);
                    var (cons, tot) = InventoryCostingMath.ConsumeFifoLayers(layers.Select(l => new FifoLayerInput(l.Id, InvUtil.Dec(l.RemainingQty), InvUtil.Dec(l.UnitCost), InvUtil.Dec(l.RemainingValue))).ToList(), qty, 0);
                    foreach (var c in cons)
                    {
                        var l = layers.First(x => x.Id == c.LayerId);
                        await store.UpdateLayerAsync(l.Id, l.Version, InvUtil.Dec(l.RemainingQty) - c.ConsumedQty, InvUtil.Dec(l.RemainingValue) - c.ConsumedValue, ct).ConfigureAwait(false);
                    }
                    tc = tot; nextVal = Math.Max(0m, val - tot);
                }
                else (tc, nextVal) = InventoryCostingMath.ComputeWeightedAverageIssue(oh, val, qty, 0);
                uc = RoundingPolicy.Default.Round(tc / qty, 4); nextOh = oh - qty;
                nextAvg = nextOh <= 0m ? 0m : RoundingPolicy.Default.Round(nextVal / nextOh, 4);
            }
            var mov = new StockMovementDto(movId, date, seq, whId, itemId, mt, dir, DecimalText.Format(qty), DecimalText.Format(uc), DecimalText.Format(tc), cc, st, srcId, lineNo, lot?.Trim(), null);
            await store.InsertMovementAsync(mov, qty, uc, tc, mt, ct).ConfigureAwait(false);
            await store.UpsertBalanceAsync(whId, itemId, nextOh, res, tr, nextVal, nextAvg, cc, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("inv.movement.posted", "inv.movement", movId, "INV-02", $"{mt}/{dir}"), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "inv.movement", movId, 1, null, null, null, null), ct).ConfigureAwait(false);
            return mov;
        }, cancellationToken);
    }
}
