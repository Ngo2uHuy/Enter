using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Purchasing.Application;

/// <summary>PUR-04 service acceptance: accepts service PO lines without warehouse stock movement, posting balanced service expense/GRNI.</summary>
[Capability("PUR-04")]
public sealed class ServiceAcceptanceService(ITransactionRunner tx, IPurchasingStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem,
    IServiceAcceptanceAccounting accounting, IPostingService posting, IOutboxWriter outbox)
{
    public Task<GoodsReceiptDto> AcceptAsync(string acceptanceNo, Guid poId, Guid siteWarehouseId, string qtyT, DateOnly date, CancellationToken ct0, Guid? poLineId = null)
    {
        if (poId == Guid.Empty || siteWarehouseId == Guid.Empty) throw PurUtil.Bad("poId", "Required.");
        if (!DecimalText.TryParse(qtyT, 8, 20, out var qty) || qty <= 0m) throw PurUtil.Bad("quantity", "> 0.");
        return tx.ExecuteAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.ReceiptPost, ct).ConfigureAwait(false);
            if (idem.Replay is { } replay)
                return await store.GetReceiptAsync(PurUtil.ReplayResourceId(replay, "pur.service_acceptance"), ct).ConfigureAwait(false)
                    ?? throw new ErpException(PlatformErrors.NotFound("service acceptance"));

            var actor = scopes.Current.RequiredUser.Value;
            var po = await store.LockOrderAsync(poId, ct).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.NotFound("purchase order"));
            if (po.Status is not ("approved" or "partially_received"))
                throw new ErpException(new ErpError("pur.order.not_approved", ErrorKind.Conflict, "PO must be approved for service acceptance."));
            if (po.CreatedBy == actor) throw PurUtil.Sod("Service acceptor cannot be PO creator (SOD-09).");
            if (date < po.OrderDate) throw PurUtil.Bad("acceptanceDate", "Acceptance date must not precede the PO date.");

            var source = poLineId is { } lid
                ? po.Lines.FirstOrDefault(l => l.Id == lid) ?? throw new ErpException(PlatformErrors.NotFound("purchase order line"))
                : po.Lines.Count == 1 ? po.Lines[0] : po.Lines.Count > 1 ? throw PurUtil.Bad("poLineId", "Required for multi-line PO.") : null;
            var itemId = source?.ItemId ?? po.ItemId;
            var ordQty = PurUtil.Dec(source?.Quantity ?? po.Quantity);
            var curRec = PurUtil.Dec(source?.ReceivedQty ?? po.ReceivedQty);
            var tol = PurUtil.Dec(po.TolerancePct);
            PurchasingMath.EnsureWithinReceiptTolerance(ordQty, curRec, qty, tol);
            var uc = PurUtil.Dec(source?.UnitPrice ?? po.UnitPrice);

            var plan = await accounting.PrepareServiceAcceptanceAsync(itemId, date, po.CurrencyCode, qty, uc, ct).ConfigureAwait(false);
            var dto = new GoodsReceiptDto(ids.NewId(), PurUtil.Txt(acceptanceNo, "acceptanceNo", 64).ToUpperInvariant(), poId, siteWarehouseId, itemId,
                DecimalText.Format(qty), "0", DecimalText.Format(uc), date, "posted", actor, actor, 1)
            {
                PoLineId = source?.Id,
                ItemCode = source?.ItemCode,
                ItemName = source?.ItemName,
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

            await outbox.AppendAsync(new IntegrationEvent("purchasing.service.accepted", 1,
                scopes.Current.RequiredCompany.Value, "purchasing.service_acceptance", dto.Id, 1,
                JsonSerializer.SerializeToElement(new { acceptanceId = dto.Id, dto.ReceiptNo, dto.PoId, dto.PoLineId, dto.ItemId, dto.Quantity, dto.ReceiptDate })), ct).ConfigureAwait(false);

            PostingLine[] glLines =
            [
                new(plan.InventoryAccountId, [], plan.FunctionalAmount, 0m, $"Service acceptance {dto.ReceiptNo}", plan.TransactionCurrency, plan.TransactionAmount, 0m, plan.ExchangeRate, plan.QuoteBasis, plan.RateType, plan.RateDate),
                new(plan.GrniAccountId, [], 0m, plan.FunctionalAmount, $"Service GRNI {dto.ReceiptNo}", plan.TransactionCurrency, 0m, plan.TransactionAmount, plan.ExchangeRate, plan.QuoteBasis, plan.RateType, plan.RateDate),
            ];
            await posting.PostAsync(new PostingRequest(plan.LedgerId, date,
                new PostingSourceKey("purchasing.service_acceptance", dto.Id, 1, "PM-021"),
                $"Service acceptance {dto.ReceiptNo}", plan.PolicyVersion, glLines), ct).ConfigureAwait(false);

            await audit.WriteAsync(new AuditEntry("pur.service.accepted", "pur.service_acceptance", dto.Id, "PUR-04", dto.ReceiptNo), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "pur.service_acceptance", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }
}
