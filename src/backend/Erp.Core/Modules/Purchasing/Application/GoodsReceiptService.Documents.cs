using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Outbox;

namespace Erp.Core.Modules.Purchasing.Application;

public sealed partial class GoodsReceiptService
{
    public Task<ReceiptDocumentOptions> DocumentOptionsAsync(Guid poId, CancellationToken ct0) => tx.ReadAsync(async ct =>
    {
        PurUtil.RequireCompany(scopes);
        await perms.RequireAsync(PurchasingPermissions.ReceiptPost, ct).ConfigureAwait(false);
        await perms.RequireAsync(PurchasingPermissions.OrderView, ct).ConfigureAwait(false);
        var po = await store.GetOrderAsync(poId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("purchase order"));
        RequireReceivable(po);
        var lineIds = po.Lines.Count == 0 ? new Guid?[] { null } : po.Lines.Select(l => (Guid?)l.Id).ToArray();
        var available = await store.GetReceiptOptionsBatchAsync(poId, lineIds, false, ct, true).ConfigureAwait(false);
        var current = available.FirstOrDefault()?.Order ?? po;
        RequireReceivable(current);
        return new ReceiptDocumentOptions(current, available.Select(o => new ReceiptDocumentSourceOptions(o.Line?.Id, o.ItemCode, o.ItemName, o.MinorUnit, o.Uoms)).ToArray());
    }, ct0);

    public Task<IReadOnlyList<ReceiptDocumentDto>> ListDocumentsAsync(int limit, CancellationToken ct0)
        => tx.ReadAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.ReceiptView, ct).ConfigureAwait(false);
            return await store.ListReceiptDocumentsAsync(Math.Clamp(limit, 1, 100), await abac.GetAllowedWarehouseIdsAsync(ct).ConfigureAwait(false), ct).ConfigureAwait(false);
        }, ct0);

    public Task<ReceiptDocumentDto> GetDocumentAsync(Guid id, CancellationToken ct0) => tx.ReadAsync(async ct =>
    {
        PurUtil.RequireCompany(scopes);
        await perms.RequireAsync(PurchasingPermissions.ReceiptView, ct).ConfigureAwait(false);
        var document = await store.GetReceiptDocumentAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("receipt document"));
        await abac.RequireWarehouseAccessAsync(document.WarehouseId, ct).ConfigureAwait(false);
        return document;
    }, ct0);

    public Task<ReceiptDocumentPreview> PreviewDocumentAsync(Guid poId, Guid warehouseId, DateOnly date, long poVersion,
        IReadOnlyList<ReceiptDocumentLineInput> inputs, CancellationToken ct0)
    {
        ValidateDocumentInput(poId, warehouseId, poVersion, inputs, false);
        return tx.ReadAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.ReceiptPost, ct).ConfigureAwait(false);
            await perms.RequireAsync(PurchasingPermissions.OrderView, ct).ConfigureAwait(false);
            await abac.RequireWarehouseAccessAsync(warehouseId, ct).ConfigureAwait(false);
            await RequireActiveReceiptWarehouseAsync(warehouseId, ct).ConfigureAwait(false);
            var options = await DocumentOptionsAsync(poId, inputs, false, ct).ConfigureAwait(false);
            var previews = PreviewDocumentLines(options, inputs, date, poVersion);
            return new ReceiptDocumentPreview(poId, poVersion, warehouseId, date, options[0].Order.CurrencyCode,
                SumStored(previews.Select(p => p.EstimatedAmount)), previews);
        }, ct0);
    }

    public Task<ReceiptDocumentDto> PostDocumentAsync(string receiptNo, Guid poId, Guid warehouseId, DateOnly date, long poVersion,
        IReadOnlyList<ReceiptDocumentLineInput> inputs, CancellationToken ct0)
    {
        var number = PurUtil.Txt(receiptNo, "receiptNo", 64).ToUpperInvariant();
        ValidateDocumentInput(poId, warehouseId, poVersion, inputs, true);
        return tx.ExecuteAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.ReceiptPost, ct).ConfigureAwait(false);
            await abac.RequireWarehouseAccessAsync(warehouseId, ct).ConfigureAwait(false);
            if (idem.Replay is { } replay)
            {
                var previous = await store.GetReceiptDocumentAsync(PurUtil.ReplayResourceId(replay, "pur.receipt_document"), ct).ConfigureAwait(false)
                    ?? throw new ErpException(PlatformErrors.NotFound("receipt document"));
                await abac.RequireWarehouseAccessAsync(previous.WarehouseId, ct).ConfigureAwait(false);
                return previous;
            }
            await RequireActiveReceiptWarehouseAsync(warehouseId, ct).ConfigureAwait(false);
            var options = await DocumentOptionsAsync(poId, inputs, false, ct).ConfigureAwait(false);
            var po = options[0].Order;
            var previews = PreviewDocumentLines(options, inputs, date, poVersion);
            if (previews.Any(p => p.ExceedsTolerance))
                throw new ErpException(new ErpError("pur.receipt.over_tolerance", ErrorKind.Conflict, "One or more receipt lines exceed their PO tolerance."));
            // Resolve all periods/policies before PO/source and stock locks. One batch avoids repeated ledger/rate reads.
            var plans = await accounting.PrepareBatchAsync(options.Select((o, i) => new ReceiptAccountingInput(
                o.Line?.ItemId ?? po.ItemId, PurUtil.Dec(previews[i].BaseQuantity), PurUtil.Dec(o.Line?.UnitPrice ?? po.UnitPrice))).ToArray(), date, po.CurrencyCode, ct).ConfigureAwait(false);
            if (plans.Count != inputs.Count || plans.Any(p => p.LedgerId != plans[0].LedgerId || p.FunctionalCurrency != plans[0].FunctionalCurrency
                || p.FunctionalScale != plans[0].FunctionalScale || p.TransactionCurrency != po.CurrencyCode))
                throw PurUtil.Bad("lines", "Receipt lines must share the company primary ledger and currency policy.");
            var lockedPo = await store.LockOrderAsync(poId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("purchase order"));
            if (lockedPo.Version != poVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            var lockedOptions = await DocumentOptionsAsync(poId, inputs, true, ct).ConfigureAwait(false);
            var lockedPreviews = PreviewDocumentLines(lockedOptions, inputs, date, poVersion);
            if (previews.Where((p, i) => p.Uom != lockedPreviews[i].Uom || p.PoLineId != lockedPreviews[i].PoLineId || p.BaseQuantity != lockedPreviews[i].BaseQuantity).Any())
                throw new ErpException(PlatformErrors.VersionMismatch());
            var policy = "PM-021/document/" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', plans.Select(p => p.PolicyVersion)))));
            var actor = scopes.Current.RequiredUser.Value;
            var documentId = ids.NewId();
            var rows = options.Select((o, i) => new GoodsReceiptDto(ids.NewId(), i == 0 ? number : $"{number}/{i + 1}", poId, warehouseId,
                o.Line?.ItemId ?? po.ItemId, previews[i].BaseQuantity, "0", o.Line?.UnitPrice ?? po.UnitPrice, date, "posted", actor, actor, 1)
            {
                UomId = previews[i].Uom.UomId,
                BaseUomId = previews[i].Uom.BaseUomId,
                ReceivedQuantity = previews[i].ReceivedQuantity,
                ConversionFactor = previews[i].Uom.ConversionFactor,
                QuantityScale = previews[i].Uom.QuantityScale,
                BaseQuantityScale = previews[i].Uom.BaseQuantityScale,
                UomPolicyVersion = previews[i].Uom.PolicyVersion,
                PoLineId = previews[i].PoLineId,
                ReceiptDocumentId = documentId,
                DocumentLineNo = i + 1,
                FunctionalAmount = DecimalText.Format(plans[i].FunctionalAmount),
                InventoryAccountId = plans[i].InventoryAccountId,
                GrniAccountId = plans[i].GrniAccountId,
                AccountPolicyVersion = plans[i].PolicyVersion,
                ItemCode = o.Line?.ItemCode ?? o.ItemCode,
                ItemName = o.Line?.ItemName ?? o.ItemName,
                UomCode = previews[i].Uom.UomCode,
                BaseUomCode = previews[i].Uom.BaseUomCode
            }).ToArray();
            var document = new ReceiptDocumentDto(documentId, number, poId, warehouseId, date, po.CurrencyCode,
                SumStored(plans.Select(p => DecimalText.Format(p.TransactionAmount))), plans[0].LedgerId, plans[0].FunctionalCurrency,
                plans[0].FunctionalScale, SumStored(plans.Select(p => DecimalText.Format(p.FunctionalAmount))), policy, "draft", actor, null, 1, rows);
            await store.InsertReceiptDocumentAsync(document, ct).ConfigureAwait(false);
            foreach (var row in rows) await store.InsertReceiptAsync(row, PurUtil.Dec(row.Quantity), PurUtil.Dec(row.UnitCost), ct).ConfigureAwait(false);
            PurchaseOrderDto nextPo;
            if (po.Lines.Count == 0)
            {
                var nextQty = PurUtil.Dec(po.ReceivedQty) + PurUtil.Dec(rows[0].Quantity);
                nextPo = po with { ReceivedQty = DecimalText.Format(nextQty), Status = nextQty >= PurUtil.Dec(po.Quantity) ? "received" : "partially_received" };
            }
            else
            {
                var incoming = rows.ToDictionary(r => r.PoLineId!.Value, r => PurUtil.Dec(r.Quantity));
                var lines = po.Lines.Select(l => incoming.TryGetValue(l.Id, out var quantity)
                    ? l with { ReceivedQty = DecimalText.Format(PurUtil.Dec(l.ReceivedQty) + quantity), Referenced = true } : l).ToArray();
                nextPo = PurchaseOrderService.Summarize(po, lines) with { Status = lines.All(l => PurUtil.Dec(l.ReceivedQty) >= PurUtil.Dec(l.Quantity)) ? "received" : "partially_received" };
            }
            await store.UpdateOrderAsync(nextPo, PurUtil.Dec(nextPo.Quantity), PurUtil.Dec(nextPo.ReceivedQty), PurUtil.Dec(nextPo.UnitPrice), PurUtil.Dec(nextPo.TotalAmount), ct).ConfigureAwait(false);
            foreach (var row in rows.Where(r => r.PoLineId.HasValue).OrderBy(r => r.PoLineId))
                await store.UpdateReceivedLineAsync(poId, row.PoLineId!.Value, PurUtil.Dec(nextPo.Lines.Single(l => l.Id == row.PoLineId).ReceivedQty), ct).ConfigureAwait(false);
            // All stock writers run before the single journal/numbering operation, in stable warehouse/item/source order.
            foreach (var row in rows.OrderBy(r => r.ItemId).ThenBy(r => r.PoLineId))
            {
                var plan = plans[row.DocumentLineNo!.Value - 1];
                var movement = await inventory.ReceiveAsync(new(row.Id, warehouseId, row.ItemId, date, PurUtil.Dec(row.Quantity),
                    plan.FunctionalUnitCost, plan.FunctionalAmount, plan.FunctionalCurrency, plan.FunctionalScale), ct).ConfigureAwait(false);
                await outbox.AppendAsync(new IntegrationEvent("purchasing.goods_receipt.posted", 1, scopes.Current.RequiredCompany.Value,
                    "purchasing.goods_receipt", row.Id, 1, JsonSerializer.SerializeToElement(new
                    {
                        receiptId = row.Id,
                        receiptDocumentId = documentId,
                        purchaseOrderId = poId,
                        purchaseOrderLineId = row.PoLineId,
                        stockMovementId = movement.Id
                    })), ct).ConfigureAwait(false);
            }
            await outbox.AppendAsync(new IntegrationEvent("purchasing.goods_receipt_document.posted", 1, scopes.Current.RequiredCompany.Value,
                "purchasing.goods_receipt_document", documentId, 1, JsonSerializer.SerializeToElement(new
                {
                    receiptDocumentId = documentId,
                    purchaseOrderId = poId,
                    receiptLineIds = rows.Select(r => r.Id).ToArray()
                })), ct).ConfigureAwait(false);
            var journalLines = plans.SelectMany((p, i) => new PostingLine[]
            {
                new(p.InventoryAccountId, [], p.FunctionalAmount, 0m, rows[i].ReceiptNo, p.TransactionCurrency, p.TransactionAmount, 0m, p.ExchangeRate, p.QuoteBasis, p.RateType, p.RateDate),
                new(p.GrniAccountId, [], 0m, p.FunctionalAmount, rows[i].ReceiptNo, p.TransactionCurrency, 0m, p.TransactionAmount, p.ExchangeRate, p.QuoteBasis, p.RateType, p.RateDate)
            }).ToArray();
            var result = await posting.PostAsync(new PostingRequest(plans[0].LedgerId, date, new("purchasing.goods_receipt_document", documentId, 1, "grni"),
                $"GRNI {number}", policy, journalLines), ct).ConfigureAwait(false);
            await store.SealReceiptDocumentAsync(documentId, result.JournalId, actor, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("pur.receipt_document.posted", "pur.receipt_document", documentId, "PUR-04", number), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "pur.receipt_document", documentId, 1, number, null, null, null), ct).ConfigureAwait(false);
            return document with { Status = "posted", PostedBy = actor, JournalId = result.JournalId };
        }, ct0);
    }

    private async Task<IReadOnlyList<ReceiptOptionsDto>> DocumentOptionsAsync(Guid poId, IReadOnlyList<ReceiptDocumentLineInput> inputs, bool lockPolicy, CancellationToken ct)
    {
        var result = await store.GetReceiptOptionsBatchAsync(poId, inputs.Select(l => l.PoLineId).ToArray(), lockPolicy, ct).ConfigureAwait(false);
        if (result.Count != inputs.Count) throw new ErpException(PlatformErrors.NotFound("purchase order receipt lines"));
        return result;
    }
    private async Task RequireActiveReceiptWarehouseAsync(Guid warehouseId, CancellationToken ct)
    {
        if (!await store.IsActiveReceiptWarehouseAsync(warehouseId, ct).ConfigureAwait(false))
            throw new ErpException(PlatformErrors.NotFound("receipt warehouse"));
    }
    private ReceiptPreviewDto[] PreviewDocumentLines(IReadOnlyList<ReceiptOptionsDto> options, IReadOnlyList<ReceiptDocumentLineInput> inputs, DateOnly date, long version)
        => options.Select((o, i) => Preview(o, inputs[i].UomId, inputs[i].Quantity, date, version, inputs[i].ExpectedUomPolicy)).ToArray();
    private static string SumStored(IEnumerable<string> values)
    {
        var sum = values.Sum(PurUtil.Dec);
        var text = DecimalText.Format(sum);
        return DecimalText.TryParse(text, 8, 20, out _) ? text : throw new ErpException(PlatformErrors.NumericOverflow("totalAmount"));
    }
    private static void ValidateDocumentInput(Guid poId, Guid warehouseId, long version, IReadOnlyList<ReceiptDocumentLineInput> inputs, bool posting)
    {
        if (poId == Guid.Empty || warehouseId == Guid.Empty || version <= 0) throw PurUtil.Bad("poId", "PO, warehouse and version required.");
        if (inputs is null || inputs.Count is < 1 or > 100 || inputs.Any(l => l is null || l.UomId == Guid.Empty
            || (posting && string.IsNullOrWhiteSpace(l.ExpectedUomPolicy)) || l.ExpectedUomPolicy?.Length > 200))
            throw PurUtil.Bad("lines", "1..100 receipt lines and preview policies required.");
        if (inputs.Select(l => l.PoLineId).Distinct().Count() != inputs.Count || (inputs.Count > 1 && inputs.Any(l => !l.PoLineId.HasValue)))
            throw PurUtil.Bad("lines.poLineId", "A source line may occur only once in a receipt document.");
    }
}
