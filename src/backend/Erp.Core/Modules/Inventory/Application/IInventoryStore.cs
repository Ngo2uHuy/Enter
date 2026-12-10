using Erp.Core.Modules.Inventory.Contracts;

namespace Erp.Core.Modules.Inventory.Application;

public interface IInventoryStore
{
    Task<IReadOnlyList<StockBalanceDto>> ListBalancesAsync(Guid? warehouseId, int limit, CancellationToken ct);
    Task<StockBalanceDto?> GetBalanceAsync(Guid warehouseId, Guid itemId, CancellationToken ct);
    Task UpsertBalanceAsync(Guid warehouseId, Guid itemId, decimal onHand, decimal reserved, decimal inTransit, decimal totalValue, decimal avgCost, string currency, CancellationToken ct);

    Task<IReadOnlyList<StockMovementDto>> ListMovementsAsync(Guid? warehouseId, Guid? itemId, int limit, CancellationToken ct);
    Task<StockMovementDto?> FindMovementBySourceAsync(string sourceType, Guid sourceId, long sourceLineNo, string purpose, CancellationToken ct);
    Task<long> NextMovementSeqAsync(Guid warehouseId, Guid itemId, CancellationToken ct);
    Task InsertMovementAsync(StockMovementDto m, decimal qty, decimal unitCost, decimal totalCost, string purpose, CancellationToken ct);

    Task<IReadOnlyList<StockReservationDto>> ListReservationsAsync(Guid? warehouseId, int limit, CancellationToken ct);
    Task<StockReservationDto?> GetReservationAsync(Guid id, CancellationToken ct);
    Task<StockReservationDto?> FindReservationBySourceAsync(string sourceType, Guid sourceId, long lineNo, CancellationToken ct);
    Task InsertReservationAsync(StockReservationDto r, decimal qty, CancellationToken ct);
    Task UpdateReservationAsync(StockReservationDto r, decimal fulfilledQty, CancellationToken ct);

    Task<IReadOnlyList<CostLayerDto>> ListOpenLayersAsync(Guid warehouseId, Guid itemId, CancellationToken ct);
    Task InsertLayerAsync(CostLayerDto l, decimal unitCost, decimal qty, decimal value, CancellationToken ct);
    Task UpdateLayerAsync(Guid id, long expectedVersion, decimal remainingQty, decimal remainingValue, CancellationToken ct);

    Task<IReadOnlyList<CostBookPolicyDto>> ListCostPoliciesAsync(int limit, CancellationToken ct);
    Task<CostBookPolicyDto?> GetCostPolicyAsync(Guid id, CancellationToken ct);
    Task InsertCostPolicyAsync(CostBookPolicyDto p, CancellationToken ct);
    Task ActivateCostPolicyAsync(CostBookPolicyDto p, Guid approvedBy, CancellationToken ct);

    Task<IReadOnlyList<CostRunDto>> ListCostRunsAsync(int limit, CancellationToken ct);
    Task<CostRunDto?> FindCostRunAsync(string periodKey, string runKind, CancellationToken ct);
    Task InsertCostRunAsync(CostRunDto r, decimal delta, Guid runBy, CancellationToken ct);

    Task<IReadOnlyList<StockTransferDto>> ListTransfersAsync(int limit, CancellationToken ct);
    Task<StockTransferDto?> GetTransferAsync(Guid id, CancellationToken ct);
    Task InsertTransferAsync(StockTransferDto t, decimal qty, decimal unitCost, CancellationToken ct);
    Task UpdateTransferAsync(StockTransferDto t, CancellationToken ct);

    Task<IReadOnlyList<StockAdjustmentDto>> ListAdjustmentsAsync(int limit, CancellationToken ct);
    Task<StockAdjustmentDto?> GetAdjustmentAsync(Guid id, CancellationToken ct);
    Task InsertAdjustmentAsync(StockAdjustmentDto a, decimal qtyDelta, decimal unitCost, decimal valDelta, CancellationToken ct);
    Task UpdateAdjustmentAsync(StockAdjustmentDto a, CancellationToken ct);

    Task<IReadOnlyList<PhysicalCountDto>> ListCountsAsync(int limit, CancellationToken ct);
    Task<PhysicalCountDto?> GetCountAsync(Guid id, CancellationToken ct);
    Task InsertCountAsync(PhysicalCountDto c, decimal sysQty, decimal unitCost, CancellationToken ct);
    Task UpdateCountAsync(PhysicalCountDto c, decimal sysQty, decimal? countedQty, decimal? varianceQty, CancellationToken ct);

    Task<IReadOnlyList<TransferDocumentDto>> ListTransferDocsAsync(int limit, CancellationToken ct);
    Task<TransferDocumentDto?> GetTransferDocAsync(Guid id, CancellationToken ct);
    Task<TransferDocumentDto?> FindTransferDocByRefAsync(string requestRef, CancellationToken ct);
    Task InsertTransferDocAsync(TransferDocumentDto d, CancellationToken ct);
    Task UpdateTransferDocAsync(TransferDocumentDto d, CancellationToken ct);
}
