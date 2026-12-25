using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.SupplyManufacturing.Contracts;

[Capability("WMS-01"), Capability("WMS-02"), Capability("WMS-03"), Capability("WMS-04"), Capability("WMS-05"), Capability("WMS-06")]
[Capability("SCM-01"), Capability("SCM-02"), Capability("SCM-03"), Capability("SCM-04")]
[Capability("PLN-01"), Capability("PLN-02"), Capability("PLN-03"), Capability("PLN-04"), Capability("PLN-05")]
[Capability("MFG-01"), Capability("MFG-02"), Capability("MFG-03"), Capability("MFG-04"), Capability("MFG-05"), Capability("MFG-06"), Capability("MFG-07")]
[Capability("QMS-01"), Capability("QMS-02"), Capability("QMS-03"), Capability("QMS-04")]
[Capability("MNT-01"), Capability("MNT-02"), Capability("MNT-03"), Capability("MNT-04"), Capability("MNT-05")]
public static class SupplyMfgPermissions
{
    public static readonly PermissionKey WmsManage = new("wms.operations.manage");
    public static readonly PermissionKey WmsCountApprove = new("wms.cycle_count.approve");
    public static readonly PermissionKey ScmManage = new("scm.shipment.manage");
    public static readonly PermissionKey PlnManage = new("pln.mrp.manage");
    public static readonly PermissionKey PlnApprove = new("pln.mrp.approve");
    public static readonly PermissionKey MfgManage = new("mfg.production.manage");
    public static readonly PermissionKey MfgRelease = new("mfg.production.release");
    public static readonly PermissionKey QmsInspect = new("qms.inspection.record");
    public static readonly PermissionKey QmsRelease = new("qms.quarantine.release");
    public static readonly PermissionKey MntManage = new("mnt.work_order.manage");
}

public sealed class SupplyMfgPermissionModule : IPermissionModule
{
    public string ModuleCode => "MFG";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(SupplyMfgPermissions.WmsManage, "WMS-01", "Manage WMS bins, putaway, picking and packing", false),
        new(SupplyMfgPermissions.WmsCountApprove, "WMS-06", "Approve WMS cycle count variances", true),
        new(SupplyMfgPermissions.ScmManage, "SCM-01", "Manage shipments, freight and POD", false),
        new(SupplyMfgPermissions.PlnManage, "PLN-03", "Create MRP proposals and pegging", false),
        new(SupplyMfgPermissions.PlnApprove, "PLN-04", "Approve planned MRP proposals", true),
        new(SupplyMfgPermissions.MfgManage, "MFG-01", "Manage BOMs, routings and production orders", false),
        new(SupplyMfgPermissions.MfgRelease, "MFG-03", "Release and close production orders", true),
        new(SupplyMfgPermissions.QmsInspect, "QMS-02", "Record QMS inspection results", false),
        new(SupplyMfgPermissions.QmsRelease, "QMS-03", "Approve QMS quarantine release or disposition", true),
        new(SupplyMfgPermissions.MntManage, "MNT-04", "Manage equipment and maintenance work orders", false)
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record BinLocationDto(Guid Id, Guid WarehouseId, string ZoneCode, string BinCode, string MaxWeightKg, string UsedWeightKg, string HazardClass, bool IsActive, long Version);
public sealed record WarehouseTaskDto(Guid Id, string TaskKind, string TaskNo, Guid WarehouseId, Guid ItemId, string? LotNo, string PickingPolicy, string PlannedQty, string ActualQty, string? SsccCode, string Status, Guid AssignedTo, Guid? ApprovedBy, long Version);
public sealed record ShipmentDto(Guid Id, string ShipmentNo, string Direction, string CarrierCode, string QuotedFreight, string ActualFreight, string CurrencyCode, string Status, int StatusSeq, string? PodReference, long Version);
public sealed record MrpProposalDto(Guid Id, string ProposalNo, string ProposalKind, Guid ItemId, Guid SiteId, string DemandSource, string GrossQty, string NetQty, DateOnly DueDate, string PeggingRef, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record ProductionOrderDto(Guid Id, string OrderNo, Guid ItemId, Guid BomVersionId, Guid? RoutingVersionId, bool IsSubcontract, string PlannedQty, string CompletedQty, string ScrapQty, string WipCost, string Status, Guid CreatedBy, Guid? ReleasedBy, long Version);
public sealed record InspectionRecordDto(Guid Id, string InspectionNo, string Stage, string SpecVersion, Guid ItemId, string LotNo, string MeasuredValue, string MinSpec, string MaxSpec, string Disposition, Guid InspectedBy, Guid? ApprovedBy, long Version);
public sealed record MaintenanceWorkOrderDto(Guid Id, string WorkOrderNo, Guid EquipmentId, string TriggerKind, string? FailureCode, string SpareCost, string LaborCost, int DowntimeMinutes, string Status, long Version);
