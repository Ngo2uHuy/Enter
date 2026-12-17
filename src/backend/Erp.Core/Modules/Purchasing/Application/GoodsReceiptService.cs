using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Inventory.Contracts;
using System.Text.Json;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Purchasing.Application;

[Capability("PUR-04")]
public sealed partial class GoodsReceiptService(ITransactionRunner tx, IPurchasingStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem,
    IReceiptAccounting accounting, IInventoryReceiptPort inventory, IPostingService posting, IOutboxWriter outbox,
    IAbacScopeEvaluator abac)
{
    public Task<IReadOnlyList<GoodsReceiptDto>> ListAsync(int limit, CancellationToken ct, bool standalone = false)
        => tx.ReadAsync(async c => { PurUtil.RequireCompany(scopes); await perms.RequireAsync(PurchasingPermissions.ReceiptView, c).ConfigureAwait(false); return await store.ListReceiptsAsync(Math.Clamp(limit, 1, 100), c, await abac.GetAllowedWarehouseIdsAsync(c).ConfigureAwait(false), standalone).ConfigureAwait(false); }, ct);

    public Task<IReadOnlyList<PurchaseOrderDto>> ListReceivableAsync(string? search, int limit, CancellationToken ct0)
        => tx.ReadAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.ReceiptPost, ct).ConfigureAwait(false);
            await perms.RequireAsync(PurchasingPermissions.OrderView, ct).ConfigureAwait(false);
            var term = search?.Trim() ?? "";
            if (term.Length > 80) throw PurUtil.Bad("search", "At most 80 characters.");
            return await store.ListReceivableOrdersAsync(term, Math.Clamp(limit, 1, 100), ct).ConfigureAwait(false);
        }, ct0);

    public Task<ReceiptOptionsDto> OptionsAsync(Guid poId, CancellationToken ct0, Guid? poLineId = null)
        => tx.ReadAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.ReceiptPost, ct).ConfigureAwait(false);
            await perms.RequireAsync(PurchasingPermissions.OrderView, ct).ConfigureAwait(false);
            var options = await OptionsCoreAsync(poId, false, ct, poLineId).ConfigureAwait(false);
            RequireReceivable(options.Order);
            return options;
        }, ct0);

    public Task<ReceiptPreviewDto> PreviewAsync(Guid poId, Guid uomId, string quantity, DateOnly date, long poVersion, CancellationToken ct0, Guid? poLineId = null)
        => tx.ReadAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.ReceiptPost, ct).ConfigureAwait(false);
            await perms.RequireAsync(PurchasingPermissions.OrderView, ct).ConfigureAwait(false);
            return Preview(await OptionsCoreAsync(poId, false, ct, poLineId).ConfigureAwait(false), uomId, quantity, date, poVersion, null);
        }, ct0);

    /// <summary>PUR-04: nhận hàng có kiểm tolerance PO và SOD-09 (người nhận ≠ người lập PO).</summary>
    public Task<GoodsReceiptDto> PostAsync(string receiptNo, Guid poId, Guid whId, string qtyT, DateOnly date, CancellationToken ct0,
        Guid? uomId = null, long? expectedPoVersion = null, string? expectedUomPolicy = null, Guid? poLineId = null)
    {
        if (poId == Guid.Empty || whId == Guid.Empty) throw PurUtil.Bad("poId", "Required.");
        if (uomId.HasValue && (expectedPoVersion is null or <= 0 || string.IsNullOrWhiteSpace(expectedUomPolicy)))
            throw PurUtil.Bad("preview", "Preview PO version and UOM policy are required.");
        return tx.ExecuteAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.ReceiptPost, ct).ConfigureAwait(false);
            await abac.RequireWarehouseAccessAsync(whId, ct).ConfigureAwait(false);
            if (idem.Replay is { } replay)
            {
                var previous = await store.GetReceiptAsync(PurUtil.ReplayResourceId(replay, "pur.receipt"), ct).ConfigureAwait(false)
                    ?? throw new ErpException(PlatformErrors.NotFound("goods receipt"));
                await abac.RequireWarehouseAccessAsync(previous.WarehouseId, ct).ConfigureAwait(false);
                return previous;
            }
            await RequireActiveReceiptWarehouseAsync(whId, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var options = await OptionsCoreAsync(poId, false, ct, poLineId).ConfigureAwait(false);
            var po = options.Order;
            var source = options.Line;
            var itemId = source?.ItemId ?? po.ItemId;
            var preview = Preview(options, uomId, qtyT, date, expectedPoVersion, expectedUomPolicy);
            var qty = PurUtil.Dec(preview.BaseQuantity);
            var ordQty = PurUtil.Dec(source?.Quantity ?? po.Quantity); var curRec = PurUtil.Dec(source?.ReceivedQty ?? po.ReceivedQty); var tol = PurUtil.Dec(po.TolerancePct);
            PurchasingMath.EnsureWithinReceiptTolerance(ordQty, curRec, qty, tol);
            var uc = PurUtil.Dec(source?.UnitPrice ?? po.UnitPrice);
            if (date < po.OrderDate) throw PurUtil.Bad("receiptDate", "Receipt date must not precede the PO date.");
            // ARCH-TXN-05: runner owns idempotency lock; periods precede the PO/source and stock locks.
            var plan = await accounting.PrepareAsync(itemId, date, po.CurrencyCode, qty, uc, ct).ConfigureAwait(false);
            var lockedPo = await store.LockOrderAsync(po.Id, ct).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.NotFound("purchase order"));
            if (lockedPo.Version != po.Version) throw new ErpException(PlatformErrors.VersionMismatch());
            var lockedPreview = Preview(await OptionsCoreAsync(poId, true, ct, source?.Id).ConfigureAwait(false), preview.Uom.UomId,
                qtyT, date, po.Version, preview.Uom.PolicyVersion);
            if (lockedPreview.Uom != preview.Uom) throw new ErpException(PlatformErrors.VersionMismatch());
            var dto = new GoodsReceiptDto(ids.NewId(), PurUtil.Txt(receiptNo, "receiptNo", 64).ToUpperInvariant(), poId, whId, itemId, DecimalText.Format(qty), "0", DecimalText.Format(uc), date, "posted", actor, actor, 1)
            {
                UomId = preview.Uom.UomId,
                BaseUomId = preview.Uom.BaseUomId,
                ReceivedQuantity = preview.ReceivedQuantity,
                ConversionFactor = preview.Uom.ConversionFactor,
                QuantityScale = preview.Uom.QuantityScale,
                BaseQuantityScale = preview.Uom.BaseQuantityScale,
                UomPolicyVersion = preview.Uom.PolicyVersion,
                PoLineId = source?.Id,
                ItemCode = source?.ItemCode ?? options.ItemCode,
                ItemName = source?.ItemName ?? options.ItemName,
                UomCode = preview.Uom.UomCode,
                BaseUomCode = preview.Uom.BaseUomCode
            };
            await store.InsertReceiptAsync(dto, qty, uc, ct).ConfigureAwait(false);
            var nextRec = curRec + qty;
            var nextPo = po with { ReceivedQty = DecimalText.Format(nextRec), Status = nextRec >= ordQty ? "received" : "partially_received" };
            if (source is not null)
            {
                var lines = po.Lines.Select(l => l.Id == source.Id ? l with { ReceivedQty = DecimalText.Format(nextRec), Referenced = true } : l).ToArray();
                nextPo = PurchaseOrderService.Summarize(po, lines) with { Status = lines.All(l => PurUtil.Dec(l.ReceivedQty) >= PurUtil.Dec(l.Quantity)) ? "received" : "partially_received" };
            }
            await store.UpdateOrderAsync(nextPo, PurUtil.Dec(nextPo.Quantity), PurUtil.Dec(nextPo.ReceivedQty), PurUtil.Dec(nextPo.UnitPrice), PurUtil.Dec(nextPo.TotalAmount), ct).ConfigureAwait(false);
            if (source is not null) await store.UpdateReceivedLineAsync(po.Id, source.Id, nextRec, ct).ConfigureAwait(false);
            var movement = await inventory.ReceiveAsync(new(dto.Id, whId, itemId, date, qty,
                plan.FunctionalUnitCost, plan.FunctionalAmount, plan.FunctionalCurrency, plan.FunctionalScale), ct).ConfigureAwait(false);
            await outbox.AppendAsync(new IntegrationEvent("purchasing.goods_receipt.posted", 1,
                scopes.Current.RequiredCompany.Value, "purchasing.goods_receipt", dto.Id, 1,
                JsonSerializer.SerializeToElement(new { receiptId = dto.Id, purchaseOrderId = po.Id, purchaseOrderLineId = source?.Id, stockMovementId = movement.Id })), ct).ConfigureAwait(false);
            // Numbering belongs to FIN-04 and is the final business lock. All effects roll back if posting fails.
            await posting.PostAsync(new PostingRequest(plan.LedgerId, date,
                new("purchasing.goods_receipt", dto.Id, 1, "grni"), $"GRNI {dto.ReceiptNo}", plan.PolicyVersion,
                [new(plan.InventoryAccountId, [], plan.FunctionalAmount, 0m, dto.ReceiptNo,
                    plan.TransactionCurrency, plan.TransactionAmount, 0m, plan.ExchangeRate, plan.QuoteBasis, plan.RateType, plan.RateDate),
                 new(plan.GrniAccountId, [], 0m, plan.FunctionalAmount, dto.ReceiptNo,
                    plan.TransactionCurrency, 0m, plan.TransactionAmount, plan.ExchangeRate, plan.QuoteBasis, plan.RateType, plan.RateDate)]), ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("pur.receipt.posted", "pur.receipt", dto.Id, "PUR-04", dto.ReceiptNo), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "pur.receipt", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    private async Task<ReceiptOptionsDto> OptionsCoreAsync(Guid poId, bool lockPolicy, CancellationToken ct, Guid? poLineId = null)
        => await store.GetReceiptOptionsAsync(poId, lockPolicy, ct, poLineId).ConfigureAwait(false)
            ?? throw new ErpException(PlatformErrors.NotFound("receivable purchase order/item/UOM"));

    private void RequireReceivable(PurchaseOrderDto po)
    {
        if (po.Status is not ("approved" or "partially_received") || po.ApprovedBy is null)
            throw new ErpException(new ErpError("pur.order.not_approved", ErrorKind.Conflict, "PO must be approved."));
        if (po.CreatedBy == scopes.Current.RequiredUser.Value) throw PurUtil.Sod("Receiver must be distinct from PO creator (SOD-09).");
    }

    private ReceiptPreviewDto Preview(ReceiptOptionsDto options, Guid? uomId, string quantity, DateOnly date, long? version, string? policy)
    {
        var po = options.Order;
        RequireReceivable(po);
        if (version.HasValue && po.Version != version) throw new ErpException(PlatformErrors.VersionMismatch());
        if (date == default || date < po.OrderDate) throw PurUtil.Bad("receiptDate", "Receipt date must not precede the PO date.");
        var uom = options.Uoms.SingleOrDefault(u => uomId.HasValue ? u.UomId == uomId : u.UomId == u.BaseUomId)
            ?? throw PurUtil.Bad("uomId", "Active item/UOM conversion required.");
        if (policy is not null && uom.PolicyVersion != policy) throw new ErpException(PlatformErrors.VersionMismatch());
        if (options.Line is { } line && (line.BaseUomId != uom.BaseUomId || line.QuantityScale != uom.BaseQuantityScale || line.MinorUnit != options.MinorUnit))
            throw new ErpException(PlatformErrors.VersionMismatch());
        if (!DecimalText.TryParse(quantity, 8, 20, out var actual) || actual <= 0m) throw PurUtil.Bad("quantity", "> 0.");
        var qty = ReceiptQuantityMath.Convert(actual, PurUtil.Dec(uom.ConversionFactor), uom.QuantityScale, uom.BaseQuantityScale);
        var ordered = PurUtil.Dec(options.Line?.Quantity ?? po.Quantity); var received = PurUtil.Dec(options.Line?.ReceivedQty ?? po.ReceivedQty);
        var maximum = ReceiptQuantityMath.Maximum(ordered, PurUtil.Dec(po.TolerancePct));
        var next = received + qty;
        var amount = PurchasingMath.ComputeAmount(qty, PurUtil.Dec(options.Line?.UnitPrice ?? po.UnitPrice), options.MinorUnit);
        if (!DecimalText.TryParse(DecimalText.Format(amount), 8, 20, out _)) throw PurUtil.Bad("quantity", "Receipt value exceeds storage precision.");
        return new(po.Id, po.Version, uom, DecimalText.Format(actual), DecimalText.Format(qty),
            DecimalText.Format(ordered - received), DecimalText.Format(Math.Max(0m, maximum - received)), DecimalText.Format(next),
            next < ordered, next > ordered, next > maximum, DecimalText.Format(amount), po.CurrencyCode)
        { PoLineId = options.Line?.Id };
    }
}
