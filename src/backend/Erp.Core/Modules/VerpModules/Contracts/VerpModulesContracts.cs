using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.VerpModules.Contracts;

[Capability("PUR-01"), Capability("PUR-02"), Capability("PUR-03")]
[Capability("INV-02"), Capability("INV-05"), Capability("WMS-01"), Capability("WMS-05")]
[Capability("MFG-02"), Capability("MFG-05")]
[Capability("FIN-10"), Capability("CST-04"), Capability("AR-02"), Capability("AP-03")]
[Capability("HRM-04"), Capability("HRM-05"), Capability("HRM-06")]
[Capability("PAY-01"), Capability("PAY-02"), Capability("PAY-05")]
public static class VerpModulesPermissions
{
    public static readonly PermissionKey PoAssignmentManage = new("pur.assignment.manage");
    public static readonly PermissionKey PoAssignmentApprove = new("pur.assignment.approve");
    public static readonly PermissionKey StockPackageManage = new("inv.package.manage");
    public static readonly PermissionKey HandoverManage = new("mfg.handover.manage");
    public static readonly PermissionKey HandoverAccept = new("mfg.handover.accept");
    public static readonly PermissionKey CostClearingManage = new("fin.cost_clearing.manage");
    public static readonly PermissionKey CostClearingApprove = new("fin.cost_clearing.approve");
    public static readonly PermissionKey AttendanceManage = new("hrm.attendance.manage");
    public static readonly PermissionKey AttendanceApprove = new("hrm.attendance.approve");
    public static readonly PermissionKey Payroll3PManage = new("pay.f3p.manage");
    public static readonly PermissionKey Payroll3PApprove = new("pay.f3p.approve");
}

public sealed class VerpModulesPermissionModule : IPermissionModule
{
    public string ModuleCode => "PUR";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(VerpModulesPermissions.PoAssignmentManage, "PUR-02", "Manage PO buyer assignments and vendor quotes", false),
        new(VerpModulesPermissions.PoAssignmentApprove, "PUR-03", "Check and approve PO buyer assignments and vendor quotes", true),
        new(VerpModulesPermissions.StockPackageManage, "INV-02", "Manage physical stock packages, split and merge", false),
        new(VerpModulesPermissions.HandoverManage, "MFG-05", "Create inter-step production handovers", false),
        new(VerpModulesPermissions.HandoverAccept, "MFG-05", "Accept inter-step production handovers", false),
        new(VerpModulesPermissions.CostClearingManage, "CST-04", "Calculate product costs and AR/AP invoice clearing", false),
        new(VerpModulesPermissions.CostClearingApprove, "FIN-10", "Approve product cost calculations and invoice clearing", true),
        new(VerpModulesPermissions.AttendanceManage, "HRM-05", "Record monthly attendance summaries and absence stats", false),
        new(VerpModulesPermissions.AttendanceApprove, "HRM-06", "Approve and lock monthly attendance for payroll", true),
        new(VerpModulesPermissions.Payroll3PManage, "PAY-02", "Calculate 3P performance payroll sheets (Production/Sales/Indirect)", true),
        new(VerpModulesPermissions.Payroll3PApprove, "PAY-05", "Approve and lock 3P payroll sheets", true)
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record PoAssignmentDto(Guid Id, string AssignmentNo, string SuggestRefNo, string SupplierCode, Guid AssigneeUserId, string CurrencyCode, string QuotedPrice, string DeliveryFee, string OtherFee, string TaxAmount, string TotalLanded, bool IsConfirmed, string Status, Guid CreatedBy, Guid? CheckedBy, Guid? ApprovedBy, long Version);
public sealed record StockPackageDto(Guid Id, string PackageCode, string WarehouseCode, string LocationPathCode, string ItemCode, string PrimaryQty, string SecondaryQty, Guid? ParentPackageId, DateOnly? ExpiryDate, string Status, long Version);
public sealed record ProductionHandoverDto(Guid Id, string HandoverNo, string ProductionOrderNo, string FromStepCode, string ToStepCode, string ItemCode, string HandoverQty, string AcceptedQty, string Status, Guid HandedOverBy, Guid? AcceptedBy, long Version);
public sealed record ProductCostCalcDto(Guid Id, string CalcNo, string PeriodYm, string ItemCode, string OutputQty, string MaterialCost, string LaborCost, string OverheadCost, string TotalCost, string UnitCost, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record InvoiceClearingDto(Guid Id, string ClearingNo, string PartyCode, string ArInvoiceRef, string ApInvoiceRef, string CurrencyCode, string ClearingAmount, string Status, Guid CreatedBy, Guid? CheckedBy, Guid? ApprovedBy, long Version);
public sealed record AttendanceSummaryDto(Guid Id, string EmployeeCode, string PeriodYm, string StandardWorkDays, string ActualWorkDays, string OvertimeHours, string PaidLeaveDays, string UnpaidLeaveDays, string SickLeaveDays, int MissingPunchCount, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record Payroll3PSheetDto(Guid Id, string SheetNo, string PeriodYm, string EmployeeCode, string P3Group, string P1PositionSalary, string P2CompetencySalary, string P3PerformanceSalary, string Total3PSalary, string CalcBasisSummary, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
