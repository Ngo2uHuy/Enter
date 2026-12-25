using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.VerpPractices.Contracts;

[Capability("INV-02"), Capability("INV-03"), Capability("SAL-02"), Capability("SAL-05"), Capability("PUR-04")]
[Capability("MFG-01"), Capability("MFG-04"), Capability("MFG-06"), Capability("CST-04")]
[Capability("QMS-01"), Capability("QMS-02"), Capability("QMS-03")]
public static class VerpPracticesPermissions
{
    public static readonly PermissionKey ReservationManage = new("inv.reservation.manage");
    public static readonly PermissionKey SubstituteManage = new("inv.substitute.manage");
    public static readonly PermissionKey MaterialSnapshotManage = new("mfg.material_snapshot.manage");
    public static readonly PermissionKey QcBatchInspect = new("qms.batch.inspect");
    public static readonly PermissionKey QcBatchApprove = new("qms.batch.approve");
    public static readonly PermissionKey OrderProgressManage = new("sal.order_progress.manage");
}

public sealed class VerpPracticesPermissionModule : IPermissionModule
{
    public string ModuleCode => "INV";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(VerpPracticesPermissions.ReservationManage, "INV-02", "Manage material reservations and priority queue", false),
        new(VerpPracticesPermissions.SubstituteManage, "INV-03", "Manage directed product substitute mappings", false),
        new(VerpPracticesPermissions.MaterialSnapshotManage, "MFG-04", "Compute production order material consumption snapshots", false),
        new(VerpPracticesPermissions.QcBatchInspect, "QMS-02", "Record QC inspection batches (SampleDetail / QuantitySummary)", false),
        new(VerpPracticesPermissions.QcBatchApprove, "QMS-03", "Approve QC batch disposition (release/rework/scrap)", true),
        new(VerpPracticesPermissions.OrderProgressManage, "SAL-05", "Manage sales order priority and fulfillment progress", false)
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record MaterialReservationDto(
    Guid Id, string ReservationNo, string SourceKind, string SourceRefNo, string WarehouseCode, string ItemCode,
    int PriorityLevel, string RequestedQty, string ReservedQty, string ConsumedQty, string ShortageQty,
    DateOnly? DeliveryDueDate, DateTimeOffset? ExpiresAt, string Status, Guid CreatedBy, long Version);

public sealed record ProductSubstituteDto(
    Guid Id, string PrimaryItemCode, string SubstituteItemCode, string ConversionRate, int PriorityOrder, bool IsActive, long Version);

public sealed record ProductionMaterialSnapshotDto(
    Guid Id, string ProductionOrderNo, string ItemCode, int GenerationNo,
    string PlannedQty, string IssuedQty, string ReturnedQty, string WipTransferExcludedQty,
    string NetConsumedQty, string ActualMaterialCost, string UnitCost, bool IsStale, DateTimeOffset CompletionMark, long Version);

public sealed record QcCriterionInput(string CriterionCode, string PassedQty, string FailedQty);

public sealed record QcInspectionBatchDto(
    Guid Id, string BatchNo, string FlowType, string EntryMode, string ItemCode, string LotNo, string AqlLevel,
    string InspectedQty, string PassedQty, string BatchNonconformingQty, string CriteriaSummaryJson,
    string Disposition, Guid InspectedBy, Guid? ApprovedBy, long Version);

public sealed record OrderPriorityProgressDto(
    Guid Id, string OrderNo, int LineNo, string ItemCode, int PriorityLevel,
    string OrderedQty, string ReservedQty, string DeliveredQty, string InvoicedQty,
    string FulfillmentStatus, DateOnly? DeliveryDueDate, long Version);
