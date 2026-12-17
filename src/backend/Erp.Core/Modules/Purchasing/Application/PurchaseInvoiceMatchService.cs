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

/// <summary>PUR-05: chỉ đối chiếu 2/3 chiều + hold khi lệch; KHÔNG sinh bút toán GL (AP-01 là chủ duy nhất ghi sổ hóa đơn NCC).</summary>
[Capability("PUR-05")]
public sealed class PurchaseInvoiceMatchService(ITransactionRunner tx, IPurchasingStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<InvoiceMatchDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { PurUtil.RequireCompany(scopes); await perms.RequireAsync(PurchasingPermissions.InvoiceView, c).ConfigureAwait(false); return await store.ListMatchesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<InvoiceMatchDto> MatchAsync(Guid poId, Guid? receiptId, Guid supplierInvoiceId, string mode, string invQtyT, string invAmtT, CancellationToken ct0, Guid? poLineId = null, Guid? invoiceLineId = null)
    {
        if (poId == Guid.Empty || supplierInvoiceId == Guid.Empty || mode is not ("two_way" or "three_way")) throw PurUtil.Bad("matchMode", "Invalid.");
        if (!DecimalText.TryParse(invQtyT, 8, 20, out var iq) || iq <= 0m || !DecimalText.TryParse(invAmtT, 8, 20, out var ia) || ia < 0m) throw PurUtil.Bad("invoiceQty", "Invalid.");
        return tx.ExecuteAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.InvoiceMatch, ct).ConfigureAwait(false);
            await perms.RequireAsync(Erp.Core.Modules.Payables.Contracts.ApPermissions.InvoiceView, ct).ConfigureAwait(false);
            if (idem.Replay is { } replay)
                return await store.GetMatchAsync(PurUtil.ReplayResourceId(replay, "pur.invoice_match"), ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("invoice match"));
            var po = await store.LockOrderAsync(poId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("purchase order"));
            var receipt = receiptId is { } receiptKey ? await store.LockReceiptAsync(receiptKey, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("goods receipt")) : null;
            var invoice = await store.GetSupplierInvoiceMatchSourceAsync(supplierInvoiceId, ct).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.NotFound("supplier invoice"));
            var allocation = invoiceLineId is { } allocationKey ? invoice.Lines.SingleOrDefault(l => l.Id == allocationKey) ?? throw new ErpException(PlatformErrors.NotFound("invoice line")) : null;
            if (allocation is null && invoice.Lines.Count > 0) throw PurUtil.Bad("invoiceLineId", "Select the invoice allocation line.");
            if (allocation is not null && (allocation.PoId != poId || allocation.PoLineId != poLineId || allocation.ReceiptId != receiptId || PurUtil.Dec(allocation.Quantity) != iq))
                throw PurUtil.Bad("invoiceLineId", "The invoice line source and quantity must match.");
            if (invoice.SupplierPartyId != po.SupplierPartyId || invoice.CurrencyCode != po.CurrencyCode || PurUtil.Dec(allocation?.NetAmount ?? invoice.SubtotalAmount) != ia)
                throw PurUtil.Bad("supplierInvoiceId", "Invoice supplier, currency and net amount must match the current scoped invoice.");
            if (invoice.State is not ("draft" or "submitted" or "approved"))
                throw PurUtil.Bad("supplierInvoiceId", "Only an unposted invoice can be matched.");
            if (po.Status is not ("approved" or "partially_received" or "received") || po.ApprovedBy is null)
                throw new ErpException(new ErpError("pur.order.not_approved", ErrorKind.Conflict, "PO must be approved."));
            if (mode == "two_way" && receiptId.HasValue) throw PurUtil.Bad("receiptId", "Two-way match must not include a goods receipt.");
            var recQty = 0m;
            if (mode == "three_way")
            {
                if (receiptId is not { } rid || rid == Guid.Empty) throw PurUtil.Bad("receiptId", "Required for 3-way match.");
                var gr = receipt ?? throw new ErpException(PlatformErrors.NotFound("goods receipt"));
                if (gr.PoId != po.Id || gr.Status != "posted" || (poLineId.HasValue && gr.PoLineId != poLineId))
                    throw PurUtil.Bad("receiptId", "Posted receipt must belong to this PO and source line.");
                poLineId = gr.PoLineId;
                recQty = PurUtil.Dec(gr.Quantity) - PurUtil.Dec(gr.ReturnedQty);
            }
            var line = PurchasingMath.ResolveOrderLine(po, poLineId);
            var otherPoQty = await store.GetOtherAllocatedQuantityAsync(supplierInvoiceId, invoiceLineId, poId, line?.Id, null, ct).ConfigureAwait(false);
            var remainingPo = Math.Max(0m, ReceiptQuantityMath.Maximum(PurUtil.Dec(line?.Quantity ?? po.Quantity), PurUtil.Dec(po.TolerancePct)) - otherPoQty);
            if (receipt is not null)
                recQty = Math.Max(0m, recQty - await store.GetOtherAllocatedQuantityAsync(supplierInvoiceId, invoiceLineId, poId, line?.Id, receiptId, ct).ConfigureAwait(false));
            var poAmt = PurUtil.Dec(line?.TotalAmount ?? po.TotalAmount);
            if (line is not null && !RoundingPolicy.IsAtScale(iq, line.QuantityScale)) throw PurUtil.Bad("invoiceQty", "Quantity must match the source base UOM precision.");
            var (qv, pv, pricePassed) = PurchasingMath.EvaluateMatch(mode, remainingPo, PurUtil.Dec(line?.UnitPrice ?? po.UnitPrice), recQty, iq, ia, PurUtil.Dec(po.TolerancePct), line?.MinorUnit ?? 0);
            var passed = pricePassed && iq <= remainingPo && (receipt is null || iq <= recQty);
            var dto = new InvoiceMatchDto(ids.NewId(), poId, receiptId, supplierInvoiceId, mode, DecimalText.Format(poAmt), DecimalText.Format(recQty), DecimalText.Format(iq), DecimalText.Format(ia), DecimalText.Format(qv), DecimalText.Format(pv), passed ? "matched" : "held", passed ? null : "Variance outside tolerance", scopes.Current.RequiredUser.Value, null, 1)
            { PoLineId = line?.Id, InvoiceLineId = invoiceLineId, PoRevision = po.RevisionNo, ReceiptVersion = receipt?.Version, IsCurrent = true };
            await store.InsertMatchAsync(dto, poAmt, recQty, iq, ia, qv, pv, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("pur.invoice.matched", "pur.invoice_match", dto.Id, "PUR-05", dto.Status), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "pur.invoice_match", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<InvoiceMatchDto> ApproveExceptionAsync(Guid id, long ver, string reason, CancellationToken ct0)
    {
        var r = PurUtil.Txt(reason, "reason", 300);
        return tx.ExecuteAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.InvoiceApproveException, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            if (idem.Replay is { } replay)
                return await store.GetMatchAsync(PurUtil.ReplayResourceId(replay, "pur.invoice_match"), ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("invoice match"));
            var cur = await store.GetMatchAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("invoice match"));
            var po = await store.LockOrderAsync(cur.PoId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("purchase order"));
            var receipt = cur.ReceiptId is { } receiptKey ? await store.LockReceiptAsync(receiptKey, ct).ConfigureAwait(false) : null;
            var invoice = await store.GetSupplierInvoiceMatchSourceAsync(cur.SupplierInvoiceId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("supplier invoice"));
            cur = await store.GetMatchAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("invoice match"));
            if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
            if (!cur.IsCurrent || cur.PoRevision != po.RevisionNo || po.ApprovedBy is null || po.Status is not ("approved" or "partially_received" or "received")
                || invoice.State is not ("draft" or "submitted" or "approved") || (cur.ReceiptId.HasValue && (receipt is null || receipt.Status != "posted" || cur.ReceiptVersion != receipt.Version)))
                throw new ErpException(new ErpError("pur.match.stale", ErrorKind.Conflict, "Rematch changed sources before approving an exception."));
            if (cur.Status != "held") throw new ErpException(new ErpError("pur.match.not_held", ErrorKind.Conflict, "Only held match can be overridden."));
            if (cur.MatchedBy == actor || invoice.CreatedBy == actor) throw PurUtil.Sod("Invoice creator and matcher cannot approve the match exception (PUR-05).");
            var next = cur with { Status = "exception_approved", ExceptionReason = r, ApprovedBy = actor };
            await store.UpdateMatchAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetMatchAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("pur.invoice.exception_approved", "pur.invoice_match", id, "PUR-05", r), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(200, "pur.invoice_match", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);
    }
}
