using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using System.Numerics;

namespace Erp.Core.Modules.Purchasing.Contracts;

public sealed record PurchaseRequisitionDto(Guid Id, string RequisitionNo, string CostCenterCode, Guid ItemId, string Quantity, string EstimatedAmount, string CurrencyCode, string Reason, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record PurchaseOrderDto(Guid Id, string PoNo, Guid SupplierPartyId, Guid ItemId, string Quantity, string ReceivedQty, string UnitPrice, string TotalAmount, string TolerancePct, string CurrencyCode, DateOnly OrderDate, long RevisionNo, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version)
{
    // Legacy scalar quantity/item/price mirror the first line only; never sum quantities of different items/UOMs.
    public IReadOnlyList<PurchaseOrderLineDto> Lines { get; init; } = [];
}
public sealed record PurchaseOrderLineInput(Guid ItemId, string Quantity, string UnitPrice, DateOnly DeliveryDate, Guid? Id = null);
public sealed record PurchaseOrderLineDto(Guid Id, int LineNo, Guid ItemId, string ItemCode, string ItemName,
    Guid BaseUomId, string BaseUomCode, int QuantityScale, string Quantity, string ReceivedQty,
    string UnitPrice, string TotalAmount, DateOnly DeliveryDate, bool Referenced = false, int MinorUnit = 0);
public sealed record PurchaseOrderLinePolicy(Guid BaseUomId, string BaseUomCode, int QuantityScale,
    string ItemCode, string ItemName, int MinorUnit);
public sealed record SupplierInvoiceMatchSource(Guid SupplierPartyId, string CurrencyCode, string SubtotalAmount, string State)
{
    public Guid CreatedBy { get; init; }
    public IReadOnlyList<Erp.Core.Modules.Payables.Contracts.SupplierInvoiceLineDto> Lines { get; init; } = [];
}
public sealed record GoodsReceiptDto(Guid Id, string ReceiptNo, Guid PoId, Guid WarehouseId, Guid ItemId, string Quantity, string ReturnedQty, string UnitCost, DateOnly ReceiptDate, string Status, Guid CreatedBy, Guid? PostedBy, long Version)
{
    // Quantity/unit cost stay in base UOM for inventory, matching and returns. Null means legacy, not an inferred snapshot.
    public Guid? UomId { get; init; }
    public Guid? BaseUomId { get; init; }
    public string? ReceivedQuantity { get; init; }
    public string? ConversionFactor { get; init; }
    public int? QuantityScale { get; init; }
    public int? BaseQuantityScale { get; init; }
    public string? UomPolicyVersion { get; init; }
    public Guid? PoLineId { get; init; }
    public Guid? ReceiptDocumentId { get; init; }
    public int? DocumentLineNo { get; init; }
    public string? FunctionalAmount { get; init; }
    public Guid? InventoryAccountId { get; init; }
    public Guid? GrniAccountId { get; init; }
    public string? AccountPolicyVersion { get; init; }
    public string? ItemCode { get; init; }
    public string? ItemName { get; init; }
    public string? UomCode { get; init; }
    public string? BaseUomCode { get; init; }
}
public sealed record ReceiptUomOption(Guid UomId, string UomCode, Guid BaseUomId, string BaseUomCode,
    string ConversionFactor, int QuantityScale, int BaseQuantityScale, string PolicyVersion);
public sealed record ReceiptOptionsDto(PurchaseOrderDto Order, string ItemCode, string ItemName, int MinorUnit,
    IReadOnlyList<ReceiptUomOption> Uoms)
{
    public PurchaseOrderLineDto? Line { get; init; }
}
public sealed record ReceiptPreviewDto(Guid PoId, long PoVersion, ReceiptUomOption Uom, string ReceivedQuantity,
    string BaseQuantity, string RemainingQuantity, string MaximumQuantity, string AfterReceiptQuantity,
    bool IsPartial, bool ExceedsOrdered, bool ExceedsTolerance, string EstimatedAmount, string CurrencyCode)
{
    public Guid? PoLineId { get; init; }
}
public sealed record InvoiceMatchDto(Guid Id, Guid PoId, Guid? ReceiptId, Guid SupplierInvoiceId, string MatchMode, string PoAmount, string ReceiptQty, string InvoiceQty, string InvoiceAmount, string QtyVariance, string PriceVariance, string Status, string? ExceptionReason, Guid MatchedBy, Guid? ApprovedBy, long Version)
{
    public Guid? PoLineId { get; init; }
    public Guid? InvoiceLineId { get; init; }
    public long? PoRevision { get; init; }
    public long? ReceiptVersion { get; init; }
    public bool IsCurrent { get; init; }
}
public sealed record PurchaseReturnDto(Guid Id, string ReturnNo, Guid ReceiptId, Guid WarehouseId, Guid ItemId, string Quantity, string Reason, string Status, Guid CreatedBy, Guid? ApprovedBy, Guid? PostedBy, long Version);

/// <summary>Quy tắc tolerance nhận hàng (PUR-04) và đối chiếu 2/3 chiều (PUR-05); không sinh bút toán GL (AP-01 sở hữu posting).</summary>
public static class PurchasingMath
{
    public static decimal ComputeAmount(decimal quantity, decimal unitPrice, int minorUnit)
    {
        if (quantity <= 0m || unitPrice < 0m || minorUnit is < 0 or > 8
            || !DecimalText.TryParse(DecimalText.Format(quantity), 8, 20, out _)
            || !DecimalText.TryParse(DecimalText.Format(unitPrice), 8, 20, out _))
            throw new ErpException(PlatformErrors.InvalidField("amount", "pur.input.invalid", "Invalid quantity/price/currency precision."));
        var product = new BigInteger(quantity * 100000000m) * new BigInteger(unitPrice * 100000000m);
        var divisor = BigInteger.Pow(10, 16 - minorUnit);
        var rounded = BigInteger.DivRem(product, divisor, out var remainder);
        if (remainder * 2 >= divisor) rounded++;
        if (rounded >= BigInteger.Pow(10, 20 + minorUnit))
            throw new ErpException(PlatformErrors.NumericOverflow("amount"));
        return (decimal)rounded / (decimal)BigInteger.Pow(10, minorUnit);
    }

    public static PurchaseOrderLineDto? ResolveOrderLine(PurchaseOrderDto order, Guid? lineId)
    {
        if (lineId.HasValue)
            return order.Lines.SingleOrDefault(l => l.Id == lineId)
                ?? throw new ErpException(PlatformErrors.NotFound("purchase order line"));
        if (order.Lines.Count == 0) return null; // Legacy: never infer a historical line/UOM.
        if (order.Lines.Count == 1) return order.Lines[0];
        throw new ErpException(PlatformErrors.InvalidField("poLineId", "pur.input.invalid", "Select the source line for a multi-line PO."));
    }

    public static void EnsureWithinReceiptTolerance(decimal orderedQty, decimal alreadyReceivedQty, decimal incomingQty, decimal tolerancePct)
    {
        if (incomingQty <= 0m) throw new ErpException(PlatformErrors.InvalidField("quantity", "pur.input.invalid", "> 0."));
        var maxAllowed = ReceiptQuantityMath.Maximum(orderedQty, tolerancePct);
        if (alreadyReceivedQty + incomingQty > maxAllowed)
            throw new ErpException(new ErpError("pur.receipt.over_tolerance", ErrorKind.Conflict, "Receipt quantity exceeds PO tolerance (PUR-04)."));
    }

    public static (decimal QtyVariance, decimal PriceVariance, bool Passed) EvaluateMatch(string mode, decimal poQty, decimal poUnitPrice, decimal receiptQty, decimal invQty, decimal invAmount, decimal tolerancePct, int minorUnit = 0)
    {
        var baseQty = mode == "two_way" ? poQty : receiptQty;
        var qtyVar = invQty - baseQty;
        if (qtyVar == 0m) qtyVar = 0m;
        var expectedAmt = ComputeAmount(invQty, poUnitPrice, minorUnit);
        var priceVar = invAmount - expectedAmt;
        if (priceVar == 0m) priceVar = 0m;
        var maxQtyDiff = baseQty <= 0m ? 0m : ReceiptQuantityMath.Maximum(baseQty, tolerancePct) - baseQty;
        var maxPriceDiff = expectedAmt <= 0m ? 0m : ComputeAmount(expectedAmt, tolerancePct, minorUnit);
        var passed = invQty > 0m && Math.Abs(priceVar) <= maxPriceDiff && invQty <= baseQty + maxQtyDiff;
        return (qtyVar, priceVar, passed);
    }
}
