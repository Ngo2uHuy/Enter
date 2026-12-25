using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Purchasing.Application;

[Capability("PUR-06")]
public sealed class PurchaseReturnService(ITransactionRunner tx, IPurchasingStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem,
    IInventoryReceiptPort inventory, IPurchaseReturnAccounting accounting, IPostingService posting, IAbacScopeEvaluator abac)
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
            if (idem.Replay is { } replay)
                return await store.GetReturnAsync(PurUtil.ReplayResourceId(replay, "pur.return"), ct).ConfigureAwait(false)
                    ?? throw new ErpException(PlatformErrors.NotFound("purchase return"));
            var gr = await store.GetReceiptAsync(receiptId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("goods receipt"));
            await abac.RequireWarehouseAccessAsync(gr.WarehouseId, ct).ConfigureAwait(false);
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
        if (idem.Replay is { } replay)
            return await store.GetReturnAsync(PurUtil.ReplayResourceId(replay, "pur.return"), ct).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.NotFound("purchase return"));
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("purchase return"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.Status != "draft") throw new ErpException(new ErpError("pur.return.invalid_state", ErrorKind.Conflict, "Only a draft purchase return can be posted."));
        if (cur.CreatedBy == actor) throw PurUtil.Sod("Independent approver required for purchase return (PUR-06).");
        var gr = await store.GetReceiptAsync(cur.ReceiptId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("goods receipt"));
        await abac.RequireWarehouseAccessAsync(gr.WarehouseId, ct).ConfigureAwait(false);
        var returnQty = PurUtil.Dec(cur.Quantity);
        var nextRet = PurUtil.Dec(gr.ReturnedQty) + returnQty;
        if (nextRet > PurUtil.Dec(gr.Quantity)) throw new ErpException(new ErpError("pur.return.exceeds_receipt", ErrorKind.Conflict, "Exceeds receipt qty."));

        // PM-027: resolve accounting/period lock before stock issue & GL reversal in the same ACID transaction.
        var postingDate = DateOnly.FromDateTime(DateTime.UtcNow);
        if (postingDate < gr.ReceiptDate) postingDate = gr.ReceiptDate;
        var plan = await accounting.PreparePurchaseReturnAsync(gr.Id, returnQty, postingDate, ct).ConfigureAwait(false);
        await inventory.ReturnAsync(new InventoryPurchaseReturnRequest(cur.Id, gr.WarehouseId, gr.ItemId, postingDate,
            returnQty, plan.UnitCost, plan.FunctionalValue, plan.FunctionalCurrency, plan.FunctionalScale), ct).ConfigureAwait(false);
        await posting.PostAsync(new PostingRequest(plan.LedgerId, postingDate,
            new PostingSourceKey("purchasing.purchase_return", cur.Id, cur.Version, "PM-027"),
            $"Purchase return {cur.ReturnNo}", plan.PolicyVersion, plan.Lines), ct).ConfigureAwait(false);

        await store.UpdateReceiptAsync(gr with { ReturnedQty = DecimalText.Format(nextRet) }, nextRet, ct).ConfigureAwait(false);
        var next = cur with { Status = "posted", ApprovedBy = actor, PostedBy = actor };
        await store.UpdateReturnAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("pur.return.posted", "pur.return", id, "PUR-06", cur.ReturnNo), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "pur.return", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);
}
