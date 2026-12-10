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

[Capability("INV-04")]
public sealed class InventoryAdjustmentService(ITransactionRunner tx, IInventoryStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<StockAdjustmentDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { InvUtil.RequireCompany(scopes); await perms.RequireAsync(InventoryPermissions.AdjustmentView, c).ConfigureAwait(false); return await store.ListAdjustmentsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<StockAdjustmentDto> CreateAsync(Guid whId, Guid itemId, DateOnly date, string qtyT, string ucT, string rc, string reason, CancellationToken ct0)
    {
        if (whId == Guid.Empty || itemId == Guid.Empty) throw InvUtil.Bad("warehouseId", "Required.");
        if (!DecimalText.TryParse(qtyT, 8, 20, out var qd) || qd == 0m || !DecimalText.TryParse(ucT, 8, 20, out var uc) || uc < 0m) throw InvUtil.Bad("quantityDelta", "Invalid.");
        var vd = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(qd, uc, "quantityDelta"), 0);
        return tx.ExecuteAsync(async ct =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(InventoryPermissions.AdjustmentCreate, ct).ConfigureAwait(false);
            var dto = new StockAdjustmentDto(ids.NewId(), whId, itemId, date, DecimalText.Format(qd), DecimalText.Format(uc), DecimalText.Format(vd), InvUtil.Txt(rc, "reasonCode", 32).ToUpperInvariant(), InvUtil.Txt(reason, "reason", 300), "draft", null, scopes.Current.RequiredUser.Value, null, null, 1);
            await store.InsertAdjustmentAsync(dto, qd, uc, vd, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("inv.adjustment.created", "inv.adjustment", dto.Id, "INV-04", dto.ReasonCode), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "inv.adjustment", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<StockAdjustmentDto> ApproveAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        InvUtil.RequireCompany(scopes);
        await perms.RequireAsync(InventoryPermissions.AdjustmentApprove, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetAdjustmentAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("stock adjustment"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.Status is not ("draft" or "submitted")) throw new ErpException(new ErpError("inv.adjustment.invalid_state", ErrorKind.Conflict, "Cannot approve."));
        if (cur.CreatedBy == actor) throw InvUtil.Sod("Maker cannot approve own adjustment (SOD-07).");
        var next = cur with { Status = "approved", ApprovedBy = actor };
        await store.UpdateAdjustmentAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetAdjustmentAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("inv.adjustment.approved", "inv.adjustment", id, "INV-04", cur.ReasonCode), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "inv.adjustment", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);

    public Task<StockAdjustmentDto> PostAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        InvUtil.RequireCompany(scopes);
        await perms.RequireAsync(InventoryPermissions.AdjustmentPost, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetAdjustmentAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("stock adjustment"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.Status != "approved") throw new ErpException(new ErpError("inv.adjustment.not_approved", ErrorKind.Conflict, "Must be approved."));
        if (cur.ApprovedBy == actor) throw InvUtil.Sod("Approver cannot post adjustment (SOD-04).");
        var bal = await store.GetBalanceAsync(cur.WarehouseId, cur.ItemId, ct).ConfigureAwait(false);
        var nextOh = InvUtil.Dec(bal?.OnHandQty) + InvUtil.Dec(cur.QuantityDelta);
        if (nextOh < 0m) throw new ErpException(new ErpError("inv.stock.insufficient", ErrorKind.Conflict, "Negative stock blocked."));
        var nextVal = Math.Max(0m, InvUtil.Dec(bal?.TotalValue) + InvUtil.Dec(cur.ValueDelta));
        await store.UpsertBalanceAsync(cur.WarehouseId, cur.ItemId, nextOh, InvUtil.Dec(bal?.ReservedQty), InvUtil.Dec(bal?.InTransitQty), nextVal, nextOh <= 0m ? 0m : RoundingPolicy.Default.Round(nextVal / nextOh, 4), bal?.CurrencyCode ?? "VND", ct).ConfigureAwait(false);
        var next = cur with { Status = "posted", PostedBy = actor };
        await store.UpdateAdjustmentAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetAdjustmentAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("inv.adjustment.posted", "inv.adjustment", id, "INV-04", cur.ValueDelta), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "inv.adjustment", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);
}
