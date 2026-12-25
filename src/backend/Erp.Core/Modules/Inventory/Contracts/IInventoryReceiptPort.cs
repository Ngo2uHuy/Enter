namespace Erp.Core.Modules.Inventory.Contracts;

public sealed record InventoryReceiptRequest(Guid ReceiptId, Guid WarehouseId, Guid ItemId,
    DateOnly PostingDate, decimal Quantity, decimal FunctionalUnitCost, decimal FunctionalValue,
    string FunctionalCurrency, int FunctionalScale);

public sealed record InventoryPurchaseReturnRequest(Guid ReturnId, Guid WarehouseId, Guid ItemId,
    DateOnly PostingDate, decimal Quantity, decimal FunctionalUnitCost, decimal FunctionalValue,
    string FunctionalCurrency, int FunctionalScale);

/// <summary>INV-02 receipt/return integration. Uses caller transaction; never commits or completes caller idempotency.</summary>
public interface IInventoryReceiptPort
{
    Task<StockMovementDto> ReceiveAsync(InventoryReceiptRequest request, CancellationToken ct);
    Task<StockMovementDto> ReturnAsync(InventoryPurchaseReturnRequest request, CancellationToken ct);
}
