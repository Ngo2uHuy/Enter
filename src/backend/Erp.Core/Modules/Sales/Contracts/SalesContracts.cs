using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.Sales.Contracts;

public sealed record PriceListDto(Guid Id, string Code, string Name, Guid ItemId, string UnitPrice, string MaxDiscountPct, string CurrencyCode, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record SalesQuoteDto(Guid Id, string QuoteNo, Guid CustomerPartyId, Guid ItemId, string Quantity, string UnitPrice, string DiscountPct, string TaxRate, string TotalAmount, string CurrencyCode, DateOnly ValidUntil, long RevisionNo, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record SalesOrderDto(Guid Id, string OrderNo, Guid CustomerPartyId, Guid ItemId, string Quantity, string DeliveredQty, string RemainingQty, string BilledQty, string UnitPrice, string DiscountPct, string TaxRate, string TotalAmount, string CurrencyCode, DateOnly OrderDate, bool IsConsignment, long RevisionNo, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version)
{
    // Header item/quantity/price are retained for legacy readers; fulfillment uses Lines only.
    public IReadOnlyList<SalesOrderLineDto> Lines { get; init; } = [];
    public Guid? LastAmendedBy { get; init; }
}
public sealed record SalesOrderLineInput(Guid ItemId, Guid? UomId, string Quantity, string UnitPrice, string DiscountPct, string TaxRate, DateOnly DeliveryDate, Guid? PriceListId = null, Guid? Id = null);
public sealed record SalesOrderLineDto(Guid Id, int LineNo, Guid ItemId, Guid UomId, Guid BaseUomId, string ConversionFactor, string Quantity, string BaseQuantity, string DeliveredQty, string BilledQty, string UnitPrice, string DiscountPct, string MaxDiscountPct, string TaxRate, string NetAmount, string TaxAmount, string TotalAmount, DateOnly DeliveryDate, Guid? PriceListId, long? PriceListVersion, int MinorUnit)
{
    public int QuantityScale { get; init; } = 8;
    public int BaseQuantityScale { get; init; } = 8;
}
public sealed record SalesLinePolicy(Guid ItemId, Guid UomId, Guid BaseUomId, decimal ConversionFactor, int QuantityScale, int BaseQuantityScale, Guid PriceListId, long PriceListVersion, decimal BaseUnitPrice, decimal MaxDiscountPct, int MinorUnit);
public sealed record CreditCheckDto(Guid Id, Guid SalesOrderId, Guid CustomerPartyId, string CreditLimit, string CurrentExposure, string OrderAmount, bool HasOverdue, string Status, string? OverrideReason, DateTimeOffset? OverrideExpiresAt, Guid CheckedBy, Guid? OverrideBy, long Version);
public sealed record SalesDeliveryDto(Guid Id, string DeliveryNo, Guid SalesOrderId, Guid WarehouseId, Guid ItemId, string Quantity, string ReturnedQty, DateOnly DeliveryDate, bool ControlTransferred, string Status, Guid CreatedBy, Guid? PostedBy, long Version)
{
    public Guid? SalesOrderLineId { get; init; }
}
public sealed record InvoiceRequestDto(Guid Id, string RequestRef, Guid SalesOrderId, Guid? DeliveryId, string BillableQty, string BillableAmount, string CurrencyCode, string Status, Guid CreatedBy, long Version)
{
    public Guid? SalesOrderLineId { get; init; }
}
public sealed record SalesReturnDto(Guid Id, string ReturnNo, Guid DeliveryId, Guid WarehouseId, Guid ItemId, string Quantity, string Reason, string Status, Guid CreatedBy, Guid? ApprovedBy, Guid? PostedBy, long Version);

/// <summary>Quy tắc giá/chiết khấu/VAT (SAL-03, PM-003, ALG-29) và kiểm tra tín dụng (SAL-04).</summary>
public static class SalesMath
{
    public static (decimal NetBase, decimal VatAmount, decimal TotalAmount) ComputeLineTotals(decimal qty, decimal unitPrice, decimal discountPct, decimal maxDiscountPct, decimal taxRate, int minorScale)
    {
        if (qty <= 0m || unitPrice < 0m || discountPct is < 0m or > 1m || taxRate is < 0m or > 1m)
            throw new ErpException(PlatformErrors.InvalidField("quantity", "sal.input.invalid", "Invalid line values."));
        if (discountPct > maxDiscountPct)
            throw new ErpException(new ErpError("sal.discount.exceeds_limit", ErrorKind.Forbidden, "Discount exceeds price list maximum (SAL-03)."));
        var gross = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(qty, unitPrice, "quantity"), minorScale);
        var net = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(gross, 1m - discountPct, "discountPct"), minorScale);
        var vat = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(net, taxRate, "taxRate"), minorScale);
        try { return (net, vat, net + vat); }
        catch (OverflowException ex) { throw new ErpException(PlatformErrors.NumericOverflow("totalAmount"), ex); }
    }

    public static bool EvaluateCreditPassed(decimal creditLimit, decimal currentExposure, decimal orderAmount, bool hasOverdue)
        => !hasOverdue && currentExposure + orderAmount <= creditLimit;
}
