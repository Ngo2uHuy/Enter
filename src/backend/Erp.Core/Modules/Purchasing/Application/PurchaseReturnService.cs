using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Purchasing.Application;

[Capability("PUR-06")]
public sealed class PurchaseReturnService(ITransactionRunner tx, IPurchasingStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<PurchaseReturnDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { PurUtil.RequireCompany(scopes); await perms.RequireAsync(PurchasingPermissions.ReturnView, c).ConfigureAwait(false); return await store.ListReturnsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<PurchaseReturnDto> CreateAsync(string returnNo, Guid receiptId, string qtyT, string reason, CancellationToken ct0)
    {
        if (receiptId == Guid.Empty) throw PurUtil.Bad("receiptId", "Required.");
        if (!DecimalText.TryParse(qtyT, 8, 20, out var qty) || qty <= 0m) throw PurUtil.Bad("quantity", "> 0.");
        return tx.ExecuteAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.ReturnCreate, ct).ConfigureAwait(false);
            var gr = await store.GetReceiptAsync(receiptId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("goods receipt"));
            if (qty > PurUtil.Dec(gr.Quantity) - PurUtil.Dec(gr.ReturnedQty)) throw new ErpException(new ErpError("pur.return.exceeds_receipt", ErrorKind.Conflict, "Return exceeds remaining receipt qty (PUR-06)."));
            var dto = new PurchaseReturnDto(ids.NewId(), PurUtil.Txt(returnNo, "returnNo", 64).ToUpperInvariant(), receiptId, gr.WarehouseId, gr.ItemId, DecimalText.Format(qty), PurUtil.Txt(reason, "reason", 300), "draft", scopes.Current.RequiredUser.Value, null, null, 1);
            await store.InsertReturnAsync(dto, qty, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("pur.return.created", "pur.return", dto.Id, "PUR-06", dto.ReturnNo), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "pur.return", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<PurchaseReturnDto> ApproveAndPostAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        PurUtil.RequireCompany(scopes);
        await perms.RequireAsync(PurchasingPermissions.ReturnApprove, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("purchase return"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.CreatedBy == actor) throw PurUtil.Sod("Independent approver required for purchase return (PUR-06).");
        var gr = await store.GetReceiptAsync(cur.ReceiptId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("goods receipt"));
        var nextRet = PurUtil.Dec(gr.ReturnedQty) + PurUtil.Dec(cur.Quantity);
        if (nextRet > PurUtil.Dec(gr.Quantity)) throw new ErpException(new ErpError("pur.return.exceeds_receipt", ErrorKind.Conflict, "Exceeds receipt qty."));
        await store.UpdateReceiptAsync(gr with { ReturnedQty = DecimalText.Format(nextRet) }, nextRet, ct).ConfigureAwait(false);
        var next = cur with { Status = "posted", ApprovedBy = actor, PostedBy = actor };
        await store.UpdateReturnAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("pur.return.posted", "pur.return", id, "PUR-06", cur.ReturnNo), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "pur.return", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);
}
