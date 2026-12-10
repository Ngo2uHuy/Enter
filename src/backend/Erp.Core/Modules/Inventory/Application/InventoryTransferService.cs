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

[Capability("INV-03")]
public sealed partial class InventoryTransferService(ITransactionRunner tx, IInventoryStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<StockTransferDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { InvUtil.RequireCompany(scopes); await perms.RequireAsync(InventoryPermissions.TransferView, c).ConfigureAwait(false); return await store.ListTransfersAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<StockTransferDto> CreateAsync(string no, Guid fromWh, Guid toWh, Guid itemId, string qtyT, DateOnly date, CancellationToken ct0)
    {
        if (fromWh == Guid.Empty || toWh == Guid.Empty || fromWh == toWh || itemId == Guid.Empty) throw InvUtil.Bad("toWarehouseId", "Distinct warehouses required.");
        if (!DecimalText.TryParse(qtyT, 8, 20, out var qty) || qty <= 0m) throw InvUtil.Bad("quantity", "> 0.");
        return tx.ExecuteAsync(async ct =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(InventoryPermissions.TransferCreate, ct).ConfigureAwait(false);
            var dto = new StockTransferDto(ids.NewId(), InvUtil.Txt(no, "transferNo", 64).ToUpperInvariant(), fromWh, toWh, itemId, DecimalText.Format(qty), "0", date, "draft", scopes.Current.RequiredUser.Value, null, null, 1);
            await store.InsertTransferAsync(dto, qty, 0m, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("inv.transfer.created", "inv.transfer", dto.Id, "INV-03", dto.TransferNo), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "inv.transfer", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<StockTransferDto> ShipAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        InvUtil.RequireCompany(scopes);
        await perms.RequireAsync(InventoryPermissions.TransferShip, ct).ConfigureAwait(false);
        var cur = await store.GetTransferAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("stock transfer"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.Status is not ("draft" or "submitted")) throw new ErpException(new ErpError("inv.transfer.invalid_state", ErrorKind.Conflict, "Cannot ship."));
        var qty = InvUtil.Dec(cur.Quantity); var src = await store.GetBalanceAsync(cur.FromWarehouseId, cur.ItemId, ct).ConfigureAwait(false);
        var oh = InvUtil.Dec(src?.OnHandQty); var res = InvUtil.Dec(src?.ReservedQty);
        if (oh - res < qty) throw new ErpException(new ErpError("inv.stock.insufficient", ErrorKind.Conflict, "Insufficient stock."));
        var (cost, remVal) = InventoryCostingMath.ComputeWeightedAverageIssue(oh, InvUtil.Dec(src?.TotalValue), qty, 0);
        var uc = RoundingPolicy.Default.Round(cost / qty, 4); var nextOh = oh - qty;
        await store.UpsertBalanceAsync(cur.FromWarehouseId, cur.ItemId, nextOh, res, InvUtil.Dec(src?.InTransitQty) + qty, remVal, nextOh <= 0m ? 0m : RoundingPolicy.Default.Round(remVal / nextOh, 4), src?.CurrencyCode ?? "VND", ct).ConfigureAwait(false);
        var next = cur with { Status = "in_transit", UnitCost = DecimalText.Format(uc), ShippedBy = scopes.Current.RequiredUser.Value };
        await store.UpdateTransferAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetTransferAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("inv.transfer.shipped", "inv.transfer", id, "INV-03", cur.TransferNo), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "inv.transfer", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);
}
