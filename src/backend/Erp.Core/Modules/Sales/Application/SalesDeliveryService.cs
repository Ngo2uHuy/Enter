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

[Capability("SAL-05")]
public sealed class SalesDeliveryService(ITransactionRunner tx, ISalesStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<SalesDeliveryDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { SalUtil.RequireCompany(scopes); await perms.RequireAsync(SalesPermissions.DeliveryView, c).ConfigureAwait(false); return await store.ListDeliveriesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    /// <summary>SAL-05: giao hàng từng phần/backorder; hỗ trợ hàng gửi bán chưa chuyển quyền kiểm soát 157 (PM-013).</summary>
    public Task<SalesDeliveryDto> PostAsync(string delivNo, Guid soId, Guid whId, string qtyT, DateOnly date, bool controlTransferred, CancellationToken ct0)
        => PostAsync(delivNo, soId, whId, qtyT, date, controlTransferred, null, ct0);

    public Task<SalesDeliveryDto> PostAsync(string delivNo, Guid soId, Guid whId, string qtyT, DateOnly date, bool controlTransferred, Guid? lineId, CancellationToken ct0)
    {
        if (soId == Guid.Empty || whId == Guid.Empty) throw SalUtil.Bad("salesOrderId", "Required.");
        if (!DecimalText.TryParse(qtyT, 8, 20, out var qty) || qty <= 0m) throw SalUtil.Bad("quantity", "> 0.");
        return tx.ExecuteAsync(async ct =>
        {
            SalUtil.RequireCompany(scopes);
            await perms.RequireAsync(SalesPermissions.DeliveryPost, ct).ConfigureAwait(false);
            var so = await store.LockOrderAsync(soId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales order"));
            if (so.Status is not ("approved" or "partially_delivered")) throw new ErpException(new ErpError("sal.order.not_approved", ErrorKind.Conflict, "SO must be approved."));
            var line = SelectLine(so, lineId);
            if (!RoundingPolicy.IsAtScale(qty, line.QuantityScale) || !RoundingPolicy.IsAtScale(RoundingPolicy.Multiply(qty, SalUtil.Dec(line.ConversionFactor), "quantity"), line.BaseQuantityScale))
                throw SalUtil.Bad("quantity", "Fulfillment quantity is not representable in the order UOM.");
            if (date < so.OrderDate) throw SalUtil.Bad("deliveryDate", "Delivery cannot precede the order date.");
            var ord = SalUtil.Dec(line.Quantity); var del = SalUtil.Dec(line.DeliveredQty);
            if (del + qty > ord) throw new ErpException(new ErpError("sal.delivery.exceeds_order", ErrorKind.Conflict, "Delivery exceeds ordered quantity (SAL-05)."));
            var actor = scopes.Current.RequiredUser.Value;
            var dto = new SalesDeliveryDto(ids.NewId(), SalUtil.Txt(delivNo, "deliveryNo", 64).ToUpperInvariant(), soId, whId, line.ItemId, DecimalText.Format(qty), "0", date, controlTransferred, "posted", actor, actor, 1) { SalesOrderLineId = line.Id };
            await store.InsertDeliveryAsync(dto, qty, ct).ConfigureAwait(false);
            var nextDel = del + qty;
            await store.UpdateLineFulfillmentAsync(so.Id, line.Id, nextDel, SalUtil.Dec(line.BilledQty), ct).ConfigureAwait(false);
            var lines = so.Lines.Select(l => l.Id == line.Id ? l with { DeliveredQty = DecimalText.Format(nextDel) } : l).ToArray();
            var next = SalesOrderService.Summarize(so with { Status = lines.All(l => SalUtil.Dec(l.DeliveredQty) == SalUtil.Dec(l.Quantity)) ? "delivered" : "partially_delivered" }, lines);
            await store.UpdateOrderAsync(next, SalUtil.Dec(next.Quantity), SalUtil.Dec(next.DeliveredQty), SalUtil.Dec(next.BilledQty), SalUtil.Dec(next.UnitPrice), SalUtil.Dec(next.DiscountPct), SalUtil.Dec(next.TotalAmount), ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("sal.delivery.posted", "sal.delivery", dto.Id, "SAL-05", dto.DeliveryNo), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "sal.delivery", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }
    internal static SalesOrderLineDto SelectLine(SalesOrderDto order, Guid? lineId)
    {
        var line = lineId.HasValue ? order.Lines.SingleOrDefault(l => l.Id == lineId) : order.Lines.Count == 1 ? order.Lines[0] : null;
        return line ?? throw SalUtil.Bad("salesOrderLineId", "Select a line belonging to this order; multi-line orders require an explicit line ID.");
    }
}
