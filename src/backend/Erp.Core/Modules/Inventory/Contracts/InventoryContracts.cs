namespace Erp.Core.Modules.Inventory.Contracts;

public sealed record StockBalanceDto(Guid WarehouseId, Guid ItemId, string OnHandQty, string ReservedQty, string AvailableQty, string InTransitQty, string? TotalValue, string? MovingAvgCost, string CurrencyCode, long Version);
public sealed record StockMovementDto(Guid Id, DateOnly PostingDate, long Seq, Guid WarehouseId, Guid ItemId, string MovementType, string Direction, string Quantity, string UnitCost, string TotalCost, string CurrencyCode, string SourceType, Guid SourceId, long SourceLineNo, string? LotSerialRef, Guid? ReversalOfId);
public sealed record StockReservationDto(Guid Id, string SourceType, Guid SourceId, long SourceLineNo, Guid WarehouseId, Guid ItemId, string ReservedQty, string FulfilledQty, string Status, DateTimeOffset? ExpiresAt, long Version);
public sealed record CostLayerDto(Guid Id, Guid WarehouseId, Guid ItemId, DateOnly PostingDate, long Seq, string? LotSerialRef, string UnitCost, string OriginalQty, string RemainingQty, string RemainingValue, Guid SourceMovementId, long Version);
public sealed record CostBookPolicyDto(Guid Id, string Code, string ItemGroup, string CostingMethod, bool AllowNegativeStock, DateOnly EffectiveFrom, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record CostRunDto(Guid Id, string PeriodKey, string CostingMethod, string RunKind, string AdjustmentDelta, string Status, Guid? JournalId, long Version);
public sealed record StockTransferDto(Guid Id, string TransferNo, Guid FromWarehouseId, Guid ToWarehouseId, Guid ItemId, string Quantity, string UnitCost, DateOnly TransferDate, string Status, Guid CreatedBy, Guid? ShippedBy, Guid? ReceivedBy, long Version);
public sealed record StockAdjustmentDto(Guid Id, Guid WarehouseId, Guid ItemId, DateOnly AdjustmentDate, string QuantityDelta, string UnitCost, string ValueDelta, string ReasonCode, string Reason, string Status, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, Guid? PostedBy, long Version);
public sealed record PhysicalCountDto(Guid Id, Guid WarehouseId, Guid ItemId, DateOnly CountDate, DateTimeOffset? FreezeAt, string SystemQty, string? CountedQty, string? VarianceQty, string UnitCost, string Status, Guid CreatedBy, Guid? CountedBy, Guid? ApprovedBy, Guid? PostedBy, long Version);
public sealed record TransferDocumentDto(Guid Id, Guid TransferId, string SeriesCode, string? DocumentNo, string RequestRef, string TransportInfo, string Status, Guid CreatedBy, Guid? IssuedBy, long Version);

public sealed record FifoLayerInput(Guid LayerId, decimal RemainingQty, decimal UnitCost, decimal RemainingValue);
public sealed record FifoConsumption(Guid LayerId, decimal ConsumedQty, decimal ConsumedValue);
