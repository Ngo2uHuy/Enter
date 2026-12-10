using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Platform.Audit;

namespace Erp.Core.Modules.Inventory.Application;

public sealed partial class InventoryCountService
{
    public Task<PhysicalCountDto> ApproveVarianceAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        InvUtil.RequireCompany(scopes);
        await perms.RequireAsync(InventoryPermissions.CountApproveVariance, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetCountAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("physical count"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.Status != "recorded") throw new ErpException(new ErpError("inv.count.not_recorded", ErrorKind.Conflict, "Must be recorded."));
        if (cur.CountedBy == actor) throw InvUtil.Sod("Counter cannot approve own variance (INV-05).");
        var next = cur with { Status = "approved", ApprovedBy = actor };
        await store.UpdateCountAsync(next, InvUtil.Dec(cur.SystemQty), InvUtil.Dec(cur.CountedQty), InvUtil.Dec(cur.VarianceQty), ct).ConfigureAwait(false);
        var saved = await store.GetCountAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("inv.count.approved", "inv.count", id, "INV-05", cur.VarianceQty ?? "0"), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "inv.count", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);

    public Task<PhysicalCountDto> PostVarianceAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        InvUtil.RequireCompany(scopes);
        await perms.RequireAsync(InventoryPermissions.CountPost, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetCountAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("physical count"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.Status != "approved") throw new ErpException(new ErpError("inv.count.not_approved", ErrorKind.Conflict, "Must be approved."));
        if (cur.ApprovedBy == actor) throw InvUtil.Sod("Approver cannot post variance (SOD-04).");
        var bal = await store.GetBalanceAsync(cur.WarehouseId, cur.ItemId, ct).ConfigureAwait(false);
        var v = InvUtil.Dec(cur.VarianceQty); var nextOh = Math.Max(0m, InvUtil.Dec(bal?.OnHandQty) + v);
        var nextVal = Math.Max(0m, InvUtil.Dec(bal?.TotalValue) + RoundingPolicy.Default.Round(RoundingPolicy.Multiply(v, InvUtil.Dec(cur.UnitCost), "variance"), 0));
        await store.UpsertBalanceAsync(cur.WarehouseId, cur.ItemId, nextOh, InvUtil.Dec(bal?.ReservedQty), InvUtil.Dec(bal?.InTransitQty), nextVal, nextOh <= 0m ? 0m : RoundingPolicy.Default.Round(nextVal / nextOh, 4), bal?.CurrencyCode ?? "VND", ct).ConfigureAwait(false);
        var next = cur with { Status = "posted", PostedBy = actor };
        await store.UpdateCountAsync(next, InvUtil.Dec(cur.SystemQty), InvUtil.Dec(cur.CountedQty), v, ct).ConfigureAwait(false);
        var saved = await store.GetCountAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("inv.count.posted", "inv.count", id, "INV-05", cur.VarianceQty ?? "0"), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "inv.count", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);
}
