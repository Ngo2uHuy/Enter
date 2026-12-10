using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Inventory.Application;

[Capability("INV-05")]
public sealed partial class InventoryCountService(ITransactionRunner tx, IInventoryStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<PhysicalCountDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { InvUtil.RequireCompany(scopes); await perms.RequireAsync(InventoryPermissions.CountView, c).ConfigureAwait(false); return await store.ListCountsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<PhysicalCountDto> CreateAndFreezeAsync(Guid whId, Guid itemId, DateOnly date, CancellationToken ct0)
    {
        if (whId == Guid.Empty || itemId == Guid.Empty) throw InvUtil.Bad("warehouseId", "Required.");
        return tx.ExecuteAsync(async ct =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(InventoryPermissions.CountFreeze, ct).ConfigureAwait(false);
            var bal = await store.GetBalanceAsync(whId, itemId, ct).ConfigureAwait(false);
            var sys = InvUtil.Dec(bal?.OnHandQty); var uc = InvUtil.Dec(bal?.MovingAvgCost);
            var dto = new PhysicalCountDto(ids.NewId(), whId, itemId, date, clock.UtcNow, DecimalText.Format(sys), null, null, DecimalText.Format(uc), "frozen", scopes.Current.RequiredUser.Value, null, null, null, 1);
            await store.InsertCountAsync(dto, sys, uc, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("inv.count.frozen", "inv.count", dto.Id, "INV-05", dto.SystemQty), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "inv.count", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<PhysicalCountDto> RecordAsync(Guid id, long ver, string countedT, CancellationToken ct0)
    {
        if (!DecimalText.TryParse(countedT, 8, 20, out var counted) || counted < 0m) throw InvUtil.Bad("countedQty", ">= 0.");
        return tx.ExecuteAsync(async ct =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(InventoryPermissions.CountRecord, ct).ConfigureAwait(false);
            var cur = await store.GetCountAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("physical count"));
            if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "frozen") throw new ErpException(new ErpError("inv.count.not_frozen", ErrorKind.Conflict, "Must be frozen."));
            var sys = InvUtil.Dec(cur.SystemQty); var v = counted - sys;
            var next = cur with { CountedQty = DecimalText.Format(counted), VarianceQty = DecimalText.Format(v), Status = "recorded", CountedBy = scopes.Current.RequiredUser.Value };
            await store.UpdateCountAsync(next, sys, counted, v, ct).ConfigureAwait(false);
            var saved = await store.GetCountAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("inv.count.recorded", "inv.count", id, "INV-05", saved.VarianceQty ?? "0"), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(200, "inv.count", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);
    }
}
