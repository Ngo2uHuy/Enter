namespace Erp.Core.Modules.Purchasing.Contracts;

public sealed record ReceiptDocumentLineInput(Guid? PoLineId, Guid UomId, string Quantity, string? ExpectedUomPolicy = null);
public sealed record ReceiptDocumentSourceOptions(Guid? PoLineId, string ItemCode, string ItemName, int MinorUnit, IReadOnlyList<ReceiptUomOption> Uoms);
public sealed record ReceiptDocumentOptions(PurchaseOrderDto Order, IReadOnlyList<ReceiptDocumentSourceOptions> Sources);
public sealed record ReceiptDocumentPreview(Guid PoId, long PoVersion, Guid WarehouseId, DateOnly ReceiptDate,
    string CurrencyCode, string EstimatedAmount, IReadOnlyList<ReceiptPreviewDto> Lines);
public sealed record ReceiptDocumentDto(Guid Id, string ReceiptNo, Guid PoId, Guid WarehouseId, DateOnly ReceiptDate,
    string CurrencyCode, string TotalAmount, Guid LedgerId, string FunctionalCurrency, int FunctionalScale,
    string FunctionalAmount, string PolicyVersion, string Status, Guid CreatedBy, Guid? PostedBy, long Version,
    IReadOnlyList<GoodsReceiptDto> Lines)
{
    public Guid? JournalId { get; init; }
}
