using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.VerpWave2Inventory.Contracts;

[Capability("INV-02"), Capability("INV-05"), Capability("WMS-01")]
public static class VerpWave2InventoryPermissions
{
    public static readonly PermissionKey BomManage = new("inv.bom.manage");
    public static readonly PermissionKey StockReqManage = new("inv.stock_req.manage");
    public static readonly PermissionKey StockReqApprove = new("inv.stock_req.approve");
    public static readonly PermissionKey LayoutManage = new("wms.layout.manage");
    public static readonly PermissionKey StockTakeConfirm = new("inv.stock_take.confirm");
}

public sealed class VerpWave2InventoryPermissionModule : IPermissionModule
{
    public string ModuleCode => "INV";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(VerpWave2InventoryPermissions.BomManage, "INV-02", "Manage multi-level product BOM and flat explosion", false),
        new(VerpWave2InventoryPermissions.StockReqManage, "INV-02", "Create and view stock inbound/outbound requirements", false),
        new(VerpWave2InventoryPermissions.StockReqApprove, "INV-02", "Approve stock requirements with SoD", true),
        new(VerpWave2InventoryPermissions.LayoutManage, "WMS-01", "Manage warehouse zone/aisle/rack/bin layout", false),
        new(VerpWave2InventoryPermissions.StockTakeConfirm, "INV-05", "Confirm stock-take period variances (accounting SoD)", true),
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record BomLineDto(string ComponentItemCode, string QtyPerBase, string ScrapRatePct);
public sealed record ProductBomDto(Guid Id, string BomCode, string ParentItemCode, int VersionNo, string BaseOutputQty, bool IsActive, IReadOnlyList<BomLineDto> Lines, long Version);
public sealed record ExplodedMaterialDto(string ComponentItemCode, string NetRequiredQty);
public sealed record StockRequirementDto(Guid Id, string ReqNo, string ReqKind, string WarehouseCode, string ItemCode, string RequestedQty, string FulfilledQty, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record WarehouseZoneBinDto(Guid Id, string WarehouseCode, string ZoneCode, string AisleCode, string RackCode, string BinCode, string MaxCapacityQty, bool IsActive, long Version);
public sealed record StockTakePeriodDto(Guid Id, string TakeNo, string PeriodYm, string WarehouseCode, string ZoneCode, string ItemCode, string BookQty, string CountedQty, string VarianceQty, string Status, Guid CreatedBy, Guid? AccountingConfirmedBy, long Version);
