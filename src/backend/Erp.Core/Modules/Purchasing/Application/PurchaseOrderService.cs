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

[Capability("PUR-03")]
public sealed class PurchaseOrderService(ITransactionRunner tx, IPurchasingStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<PurchaseOrderDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { PurUtil.RequireCompany(scopes); await perms.RequireAsync(PurchasingPermissions.OrderView, c).ConfigureAwait(false); return await store.ListOrdersAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<PurchaseOrderDto> GetAsync(Guid id, CancellationToken ct0) => tx.ReadAsync(async ct =>
    {
        PurUtil.RequireCompany(scopes);
        await perms.RequireAsync(PurchasingPermissions.OrderView, ct).ConfigureAwait(false);
        return await store.GetOrderAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("purchase order"));
    }, ct0);

    public Task<PurchaseOrderDto> CreateAsync(string poNo, Guid supId, Guid itemId, string qtyT, string priceT, string tolT,
        string cur, DateOnly date, CancellationToken ct0, IReadOnlyList<PurchaseOrderLineInput>? inputs = null)
        => tx.ExecuteAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.OrderCreate, ct).ConfigureAwait(false);
            if (date == default) throw PurUtil.Bad("orderDate", "Required.");
            await RequireSupplierAsync(supId, ct).ConfigureAwait(false);
            if (!DecimalText.TryParse(tolT, 6, 10, out var tol) || tol is < 0m or > 0.5m) throw PurUtil.Bad("tolerancePct", "0..0.5.");
            var currency = PurUtil.Txt(cur, "currencyCode", 3).ToUpperInvariant();
            var lines = await BuildLinesAsync(inputs ?? [new(itemId, qtyT, priceT, date)], [], currency, date, ct).ConfigureAwait(false);
            var dto = Summarize(new PurchaseOrderDto(ids.NewId(), PurUtil.Txt(poNo, "poNo", 64).ToUpperInvariant(), supId,
                itemId, "0", "0", "0", "0", DecimalText.Format(tol), currency, date, 1, "submitted", scopes.Current.RequiredUser.Value, null, 1), lines);
            await store.InsertOrderAsync(dto, PurUtil.Dec(dto.Quantity), PurUtil.Dec(dto.UnitPrice), PurUtil.Dec(dto.TotalAmount), tol, ct).ConfigureAwait(false);
            await store.SaveOrderLinesAsync(dto.Id, lines, ct).ConfigureAwait(false);
            await CompleteAsync(dto, "created", 201, ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<PurchaseOrderDto> ApproveAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        PurUtil.RequireCompany(scopes);
        await perms.RequireAsync(PurchasingPermissions.OrderApprove, ct).ConfigureAwait(false);
        var current = await LockAsync(id, ver, ct).ConfigureAwait(false);
        if (current.Status != "submitted") throw StateError();
        if (current.CreatedBy == scopes.Current.RequiredUser.Value) throw PurUtil.Sod("Buyer cannot approve own PO (PUR-03).");
        return await SaveAsync(current with { Status = "approved", ApprovedBy = scopes.Current.RequiredUser.Value }, "approved", false, ct).ConfigureAwait(false);
    }, ct0);

    public Task<PurchaseOrderDto> AmendLinesAsync(Guid id, long version, IReadOnlyList<PurchaseOrderLineInput> inputs, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.OrderAmend, ct).ConfigureAwait(false);
            var current = await LockAsync(id, version, ct).ConfigureAwait(false);
            RequireAmendable(current);
            if (current.Lines.Count == 0 && (PurUtil.Dec(current.ReceivedQty) > 0m || await store.HasLegacyOrderReferencesAsync(current.Id, ct).ConfigureAwait(false)))
                throw PurUtil.Bad("lines", "Legacy received PO requires reconciliation before introducing source lines.");
            await RequireSupplierAsync(current.SupplierPartyId, ct).ConfigureAwait(false);
            var lines = await BuildLinesAsync(inputs, current.Lines, current.CurrencyCode, current.OrderDate, ct).ConfigureAwait(false);
            var next = Summarize(current, lines) with { Status = "submitted", ApprovedBy = null, RevisionNo = current.RevisionNo + 1 };
            return await SaveAsync(next, "amended", true, ct).ConfigureAwait(false);
        }, ct0);

    public Task<PurchaseOrderDto> AmendAsync(Guid id, long version, string quantity, string price, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.OrderAmend, ct).ConfigureAwait(false);
            var current = await LockAsync(id, version, ct).ConfigureAwait(false);
            RequireAmendable(current);
            if (current.Lines.Count > 1) throw PurUtil.Bad("lines", "Use the versioned line amendment for a multi-line PO.");
            PurchaseOrderDto next;
            if (current.Lines.Count == 1)
            {
                var line = current.Lines[0];
                var lines = await BuildLinesAsync([new(line.ItemId, quantity, price, line.DeliveryDate, line.Id)], current.Lines,
                    current.CurrencyCode, current.OrderDate, ct).ConfigureAwait(false);
                next = Summarize(current, lines);
            }
            else
            {
                // Preserve the pre-line legacy contract; do not invent a historical UOM snapshot.
                var qty = Parse(quantity, "quantity"); var unitPrice = Parse(price, "unitPrice");
                if (qty <= 0m || qty < PurUtil.Dec(current.ReceivedQty)) throw PurUtil.Bad("quantity", "Cannot amend below received quantity.");
                next = current with { Quantity = quantity, UnitPrice = price, TotalAmount = DecimalText.Format(RoundingPolicy.Default.Round(RoundingPolicy.Multiply(qty, unitPrice, "quantity"), 0)) };
            }
            next = next with { Status = "submitted", ApprovedBy = null, RevisionNo = current.RevisionNo + 1 };
            return await SaveAsync(next, "amended", next.Lines.Count > 0, ct).ConfigureAwait(false);
        }, ct0);

    private async Task<IReadOnlyList<PurchaseOrderLineDto>> BuildLinesAsync(IReadOnlyList<PurchaseOrderLineInput> inputs,
        IReadOnlyList<PurchaseOrderLineDto> previous, string currency, DateOnly orderDate, CancellationToken ct)
    {
        if (inputs is null || inputs.Count is < 1 or > 100 || inputs.Any(l => l is null || l.ItemId == Guid.Empty))
            throw PurUtil.Bad("lines", "1..100 lines with an item are required.");
        var policies = new Dictionary<Guid, PurchaseOrderLinePolicy>();
        foreach (var item in inputs.Select(l => l.ItemId).Distinct().Order())
            policies[item] = await store.GetOrderLinePolicyAsync(item, currency, ct).ConfigureAwait(false)
                ?? throw PurUtil.Bad("lines.itemId", "Active item, base UOM and currency are required.");
        var result = new List<PurchaseOrderLineDto>(inputs.Count);
        var seen = new HashSet<Guid>();
        foreach (var input in inputs)
        {
            var old = input.Id.HasValue ? previous.SingleOrDefault(l => l.Id == input.Id) : null;
            if (input.Id.HasValue && old is null) throw PurUtil.Bad("lines.id", "Line does not belong to this PO.");
            var lineId = old?.Id ?? ids.NewId();
            if (!seen.Add(lineId)) throw PurUtil.Bad("lines.id", "Duplicate source line.");
            var policy = policies[input.ItemId];
            var qty = Parse(input.Quantity, "lines.quantity"); var price = Parse(input.UnitPrice, "lines.unitPrice");
            if (qty <= 0m || !RoundingPolicy.IsAtScale(qty, policy.QuantityScale) || input.DeliveryDate < orderDate)
                throw PurUtil.Bad("lines", "Positive quantity in base UOM precision and delivery on/after the order date are required.");
            var received = old is null ? 0m : PurUtil.Dec(old.ReceivedQty);
            if (qty < received && (old is null || qty != PurUtil.Dec(old.Quantity)))
                throw new ErpException(new ErpError("pur.order.below_received", ErrorKind.Conflict, "Cannot amend below received quantity."));
            var referenced = old is not null && (old.Referenced || received > 0m);
            if (referenced && (old!.ItemId != input.ItemId || old.BaseUomId != policy.BaseUomId
                || old.QuantityScale != policy.QuantityScale || old.MinorUnit != policy.MinorUnit || PurUtil.Dec(old.UnitPrice) != price))
                throw PurUtil.Bad("lines", "Referenced source identity/UOM/price is immutable; use an adjustment.");
            var total = PurchasingMath.ComputeAmount(qty, price, policy.MinorUnit);
            _ = Parse(DecimalText.Format(total), "lines.totalAmount");
            result.Add(new(lineId, result.Count + 1, input.ItemId, referenced ? old!.ItemCode : policy.ItemCode,
                referenced ? old!.ItemName : policy.ItemName, policy.BaseUomId, referenced ? old!.BaseUomCode : policy.BaseUomCode,
                policy.QuantityScale, DecimalText.Format(qty), DecimalText.Format(received), DecimalText.Format(price), DecimalText.Format(total), input.DeliveryDate, referenced, policy.MinorUnit));
        }
        if (previous.Any(l => !seen.Contains(l.Id) && (l.Referenced || PurUtil.Dec(l.ReceivedQty) > 0m)))
            throw PurUtil.Bad("lines", "Cannot remove a referenced source line.");
        return result;
    }

    internal static PurchaseOrderDto Summarize(PurchaseOrderDto order, IReadOnlyList<PurchaseOrderLineDto> lines)
    {
        var first = lines[0];
        var total = lines.Sum(l => PurUtil.Dec(l.TotalAmount));
        _ = Parse(DecimalText.Format(total), "totalAmount");
        return order with
        {
            ItemId = first.ItemId,
            Quantity = first.Quantity,
            ReceivedQty = first.ReceivedQty,
            UnitPrice = first.UnitPrice,
            TotalAmount = DecimalText.Format(total),
            Lines = lines
        };
    }

    private async Task<PurchaseOrderDto> LockAsync(Guid id, long version, CancellationToken ct)
    {
        var current = await store.LockOrderAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("purchase order"));
        if (current.Version != version) throw new ErpException(PlatformErrors.VersionMismatch());
        return current;
    }
    private async Task RequireSupplierAsync(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty || !await store.IsActiveSupplierAsync(id, ct).ConfigureAwait(false)) throw PurUtil.Bad("supplierPartyId", "Active supplier in scope required.");
    }
    private async Task<PurchaseOrderDto> SaveAsync(PurchaseOrderDto next, string action, bool saveLines, CancellationToken ct)
    {
        await store.UpdateOrderAsync(next, PurUtil.Dec(next.Quantity), PurUtil.Dec(next.ReceivedQty), PurUtil.Dec(next.UnitPrice), PurUtil.Dec(next.TotalAmount), ct).ConfigureAwait(false);
        if (saveLines) await store.SaveOrderLinesAsync(next.Id, next.Lines, ct).ConfigureAwait(false);
        var saved = next with { Version = next.Version + 1 };
        await CompleteAsync(saved, action, 200, ct).ConfigureAwait(false);
        return saved;
    }
    private async Task CompleteAsync(PurchaseOrderDto order, string action, int status, CancellationToken ct)
    {
        await audit.WriteAsync(new AuditEntry($"pur.order.{action}", "pur.order", order.Id, "PUR-03", $"{order.PoNo}; revision {order.RevisionNo}; {order.Lines.Count} lines"), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(status, "pur.order", order.Id, order.Version, null, null, null, null), ct).ConfigureAwait(false);
    }
    private static decimal Parse(string value, string field) => DecimalText.TryParse(value, 8, 20, out var parsed) && parsed >= 0m
        ? parsed : throw PurUtil.Bad(field, "Invalid decimal/storage precision.");
    private static void RequireAmendable(PurchaseOrderDto order)
    {
        if (order.Status is not ("submitted" or "approved" or "partially_received" or "received")) throw StateError();
    }
    private static ErpException StateError() => new(new ErpError("pur.order.invalid_state", ErrorKind.Conflict, "PO state does not allow this command."));
}
