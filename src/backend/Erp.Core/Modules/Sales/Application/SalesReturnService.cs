using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Sales.Application;

[Capability("SAL-07")]
public sealed class SalesReturnService(ITransactionRunner tx, ISalesStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<SalesReturnDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { SalUtil.RequireCompany(scopes); await perms.RequireAsync(SalesPermissions.ReturnView, c).ConfigureAwait(false); return await store.ListReturnsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<SalesReturnDto> CreateAsync(string returnNo, Guid deliveryId, string qtyT, string reason, CancellationToken ct0)
    {
        if (deliveryId == Guid.Empty) throw SalUtil.Bad("deliveryId", "Required.");
        if (!DecimalText.TryParse(qtyT, 8, 20, out var qty) || qty <= 0m) throw SalUtil.Bad("quantity", "> 0.");
        return tx.ExecuteAsync(async ct =>
        {
            SalUtil.RequireCompany(scopes);
            await perms.RequireAsync(SalesPermissions.ReturnCreate, ct).ConfigureAwait(false);
            var del = await store.GetDeliveryAsync(deliveryId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales delivery"));
            if (qty > SalUtil.Dec(del.Quantity) - SalUtil.Dec(del.ReturnedQty)) throw new ErpException(new ErpError("sal.return.exceeds_delivery", ErrorKind.Conflict, "Return exceeds delivered qty (SAL-07)."));
            var dto = new SalesReturnDto(ids.NewId(), SalUtil.Txt(returnNo, "returnNo", 64).ToUpperInvariant(), deliveryId, del.WarehouseId, del.ItemId, DecimalText.Format(qty), SalUtil.Txt(reason, "reason", 300), "draft", scopes.Current.RequiredUser.Value, null, null, 1);
            await store.InsertReturnAsync(dto, qty, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("sal.return.created", "sal.return", dto.Id, "SAL-07", dto.ReturnNo), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "sal.return", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<SalesReturnDto> ApproveAndPostAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        SalUtil.RequireCompany(scopes);
        await perms.RequireAsync(SalesPermissions.ReturnApprove, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales return"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.CreatedBy == actor) throw SalUtil.Sod("Independent approver required for sales return (SAL-07).");
        var del = await store.GetDeliveryAsync(cur.DeliveryId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales delivery"));
        _ = await store.LockOrderAsync(del.SalesOrderId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales order"));
        del = await store.GetDeliveryAsync(cur.DeliveryId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales delivery"));
        var nextRet = SalUtil.Dec(del.ReturnedQty) + SalUtil.Dec(cur.Quantity);
        if (nextRet > SalUtil.Dec(del.Quantity)) throw new ErpException(new ErpError("sal.return.exceeds_delivery", ErrorKind.Conflict, "Exceeds delivered qty."));
        await store.UpdateDeliveryAsync(del with { ReturnedQty = DecimalText.Format(nextRet) }, nextRet, ct).ConfigureAwait(false);
        var next = cur with { Status = "posted", ApprovedBy = actor, PostedBy = actor };
        await store.UpdateReturnAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("sal.return.posted", "sal.return", id, "SAL-07", cur.ReturnNo), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "sal.return", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);
}
