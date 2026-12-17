using Erp.Core.Modules.Purchasing.Contracts;

namespace Erp.Core.Modules.Purchasing.Application;

public interface IPurchasingStore
{
    Task<IReadOnlyList<PurchaseRequisitionDto>> ListRequisitionsAsync(int limit, CancellationToken ct);
    Task<PurchaseRequisitionDto?> GetRequisitionAsync(Guid id, CancellationToken ct);
    Task InsertRequisitionAsync(PurchaseRequisitionDto r, decimal qty, decimal estAmt, CancellationToken ct);
    Task UpdateRequisitionAsync(PurchaseRequisitionDto r, CancellationToken ct);

    Task<IReadOnlyList<PurchaseOrderDto>> ListOrdersAsync(int limit, CancellationToken ct);
    Task<PurchaseOrderDto?> GetOrderAsync(Guid id, CancellationToken ct);
    Task<PurchaseOrderDto?> LockOrderAsync(Guid id, CancellationToken ct);
    Task<ReceiptOptionsDto?> GetReceiptOptionsAsync(Guid poId, bool lockPolicy, CancellationToken ct, Guid? poLineId = null);
    Task<IReadOnlyList<ReceiptOptionsDto>> GetReceiptOptionsBatchAsync(Guid poId, IReadOnlyList<Guid?> lineIds, bool lockPolicy, CancellationToken ct, bool skipUnavailable = false);
    Task<IReadOnlyList<PurchaseOrderDto>> ListReceivableOrdersAsync(string search, int limit, CancellationToken ct);
    Task InsertOrderAsync(PurchaseOrderDto o, decimal qty, decimal price, decimal total, decimal tol, CancellationToken ct);
    Task UpdateOrderAsync(PurchaseOrderDto o, decimal qty, decimal recQty, decimal price, decimal total, CancellationToken ct);
    Task<bool> IsActiveSupplierAsync(Guid supplierId, CancellationToken ct);
    Task<bool> IsActiveReceiptWarehouseAsync(Guid warehouseId, CancellationToken ct);
    Task<bool> HasLegacyOrderReferencesAsync(Guid poId, CancellationToken ct);
    Task<SupplierInvoiceMatchSource?> GetSupplierInvoiceMatchSourceAsync(Guid invoiceId, CancellationToken ct);
    Task<PurchaseOrderLinePolicy?> GetOrderLinePolicyAsync(Guid itemId, string currency, CancellationToken ct);
    Task SaveOrderLinesAsync(Guid poId, IReadOnlyList<PurchaseOrderLineDto> lines, CancellationToken ct);
    Task UpdateReceivedLineAsync(Guid poId, Guid lineId, decimal receivedQty, CancellationToken ct);

    Task<IReadOnlyList<GoodsReceiptDto>> ListReceiptsAsync(int limit, CancellationToken ct, IReadOnlySet<Guid>? warehouseIds = null, bool standalone = false);
    Task<GoodsReceiptDto?> GetReceiptAsync(Guid id, CancellationToken ct);
    Task<GoodsReceiptDto?> LockReceiptAsync(Guid id, CancellationToken ct);
    Task InsertReceiptAsync(GoodsReceiptDto r, decimal qty, decimal unitCost, CancellationToken ct);
    Task UpdateReceiptAsync(GoodsReceiptDto r, decimal returnedQty, CancellationToken ct);
    Task<IReadOnlyList<ReceiptDocumentDto>> ListReceiptDocumentsAsync(int limit, IReadOnlySet<Guid>? warehouseIds, CancellationToken ct);
    Task<ReceiptDocumentDto?> GetReceiptDocumentAsync(Guid id, CancellationToken ct);
    Task InsertReceiptDocumentAsync(ReceiptDocumentDto document, CancellationToken ct);
    Task SealReceiptDocumentAsync(Guid id, Guid journalId, Guid actor, CancellationToken ct);

    Task<IReadOnlyList<InvoiceMatchDto>> ListMatchesAsync(int limit, CancellationToken ct);
    Task<InvoiceMatchDto?> GetMatchAsync(Guid id, CancellationToken ct);
    Task InsertMatchAsync(InvoiceMatchDto m, decimal poAmt, decimal recQty, decimal invQty, decimal invAmt, decimal qv, decimal pv, CancellationToken ct);
    Task UpdateMatchAsync(InvoiceMatchDto m, CancellationToken ct);
    Task<decimal> GetOtherAllocatedQuantityAsync(Guid invoiceId, Guid? invoiceLineId, Guid poId, Guid? poLineId, Guid? receiptId, CancellationToken ct);

    Task<IReadOnlyList<PurchaseReturnDto>> ListReturnsAsync(int limit, CancellationToken ct);
    Task<PurchaseReturnDto?> GetReturnAsync(Guid id, CancellationToken ct);
    Task InsertReturnAsync(PurchaseReturnDto r, decimal qty, CancellationToken ct);
    Task UpdateReturnAsync(PurchaseReturnDto r, CancellationToken ct);
}
