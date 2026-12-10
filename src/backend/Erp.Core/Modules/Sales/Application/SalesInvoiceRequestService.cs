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

[Capability("SAL-06")]
public sealed class SalesInvoiceRequestService(ITransactionRunner tx, ISalesStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<InvoiceRequestDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { SalUtil.RequireCompany(scopes); await perms.RequireAsync(SalesPermissions.InvoiceReqView, c).ConfigureAwait(false); return await store.ListInvoiceRequestsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    /// <summary>SAL-06: yêu cầu xuất HĐ idempotent theo requestRef; chặn vượt billable qty; số/ký thuộc TAX-12, AR-01 ghi công nợ.</summary>
    public Task<InvoiceRequestDto> CreateAsync(string reqRef, Guid soId, Guid? deliveryId, string qtyT, CancellationToken ct0)
        => CreateAsync(reqRef, soId, deliveryId, qtyT, null, ct0);

    public Task<InvoiceRequestDto> CreateAsync(string reqRef, Guid soId, Guid? deliveryId, string qtyT, Guid? lineId, CancellationToken ct0)
    {
        if (soId == Guid.Empty) throw SalUtil.Bad("salesOrderId", "Required.");
        if (!DecimalText.TryParse(qtyT, 8, 20, out var qty) || qty <= 0m) throw SalUtil.Bad("billableQty", "> 0.");
        var r = SalUtil.Txt(reqRef, "requestRef", 64);
        return tx.ExecuteAsync(async ct =>
        {
            SalUtil.RequireCompany(scopes);
            await perms.RequireAsync(SalesPermissions.InvoiceReqCreate, ct).ConfigureAwait(false);
            var so = await store.LockOrderAsync(soId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales order"));
            var line = SalesDeliveryService.SelectLine(so, lineId);
            if (!RoundingPolicy.IsAtScale(qty, line.QuantityScale) || !RoundingPolicy.IsAtScale(RoundingPolicy.Multiply(qty, SalUtil.Dec(line.ConversionFactor), "quantity"), line.BaseQuantityScale))
                throw SalUtil.Bad("quantity", "Fulfillment quantity is not representable in the order UOM.");
            if (await store.FindInvoiceRequestByRefAsync(r, ct).ConfigureAwait(false) is { } ex)
            {
                if (ex.SalesOrderId != soId || ex.SalesOrderLineId != line.Id || ex.DeliveryId != deliveryId || SalUtil.Dec(ex.BillableQty) != qty)
                    throw new ErpException(new ErpError("sal.invoice.reference_conflict", ErrorKind.Conflict, "Request reference is already bound to different invoice data."));
                await idem.CompleteAsync(new(201, "sal.invoice_request", ex.Id, ex.Version, null, null, null, null), ct).ConfigureAwait(false);
                return ex;
            }
            if (so.Status is not ("approved" or "partially_delivered" or "delivered"))
                throw new ErpException(new ErpError("sal.order.not_approved", ErrorKind.Conflict, "SO must be approved before billing."));
            // Shipment is the S1 trade default. Invoice-on-order needs an explicit approved policy, not a missing delivery ID.
            if (!deliveryId.HasValue) throw SalUtil.Bad("deliveryId", "A posted control-transferred shipment is required for trade billing.");
            var delivery = await store.GetDeliveryAsync(deliveryId.Value, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales delivery"));
            if (delivery.SalesOrderId != so.Id || delivery.SalesOrderLineId != line.Id || delivery.Status != "posted" || !delivery.ControlTransferred)
                throw SalUtil.Bad("deliveryId", "Shipment must belong to this order line and transfer control.");
            var already = await store.GetDeliveryBilledQtyAsync(delivery.Id, ct).ConfigureAwait(false);
            var billed = SalUtil.Dec(line.BilledQty);
            if (already + qty > SalUtil.Dec(delivery.Quantity) - SalUtil.Dec(delivery.ReturnedQty) || billed + qty > SalUtil.Dec(line.DeliveredQty))
                throw new ErpException(new ErpError("sal.invoice.exceeds_billable", ErrorKind.Conflict, "Exceeds unbilled delivered quantity (SAL-06)."));
            // Cumulative difference allocates the final rounding residual once across partial requests.
            var (_, _, cumulative) = SalesMath.ComputeLineTotals(billed + qty, SalUtil.Dec(line.UnitPrice), SalUtil.Dec(line.DiscountPct), SalUtil.Dec(line.MaxDiscountPct), SalUtil.Dec(line.TaxRate), line.MinorUnit);
            var prior = billed == 0m ? 0m : SalesMath.ComputeLineTotals(billed, SalUtil.Dec(line.UnitPrice), SalUtil.Dec(line.DiscountPct), SalUtil.Dec(line.MaxDiscountPct), SalUtil.Dec(line.TaxRate), line.MinorUnit).TotalAmount;
            var amt = cumulative - prior;
            var dto = new InvoiceRequestDto(ids.NewId(), r, soId, deliveryId, DecimalText.Format(qty), DecimalText.Format(amt), so.CurrencyCode, "requested", scopes.Current.RequiredUser.Value, 1) { SalesOrderLineId = line.Id };
            await store.InsertInvoiceRequestAsync(dto, qty, amt, ct).ConfigureAwait(false);
            await store.UpdateLineFulfillmentAsync(so.Id, line.Id, SalUtil.Dec(line.DeliveredQty), billed + qty, ct).ConfigureAwait(false);
            var next = SalesOrderService.Summarize(so, so.Lines.Select(l => l.Id == line.Id ? l with { BilledQty = DecimalText.Format(billed + qty) } : l).ToArray());
            await store.UpdateOrderAsync(next, SalUtil.Dec(next.Quantity), SalUtil.Dec(next.DeliveredQty), SalUtil.Dec(next.BilledQty), SalUtil.Dec(next.UnitPrice), SalUtil.Dec(next.DiscountPct), SalUtil.Dec(next.TotalAmount), ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("sal.invoice_request.created", "sal.invoice_request", dto.Id, "SAL-06", r), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "sal.invoice_request", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }
}
