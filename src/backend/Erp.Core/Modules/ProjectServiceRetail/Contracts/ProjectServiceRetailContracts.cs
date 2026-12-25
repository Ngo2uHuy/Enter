using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.ProjectServiceRetail.Contracts;

[Capability("PRJ-01"), Capability("PRJ-02"), Capability("PRJ-03"), Capability("PRJ-04"), Capability("PRJ-05")]
[Capability("SVC-01"), Capability("SVC-02"), Capability("SVC-03"), Capability("SVC-04"), Capability("SVC-05"), Capability("SVC-06")]
[Capability("RET-01"), Capability("RET-02"), Capability("RET-03"), Capability("RET-04"), Capability("RET-05")]
public static class ProjectServiceRetailPermissions
{
    public static readonly PermissionKey ProjectManage = new("prj.project.manage");
    public static readonly PermissionKey ProjectApprove = new("prj.baseline.approve");
    public static readonly PermissionKey ServiceManage = new("svc.ticket.manage");
    public static readonly PermissionKey RetailOperate = new("ret.pos.operate");
    public static readonly PermissionKey RetailReconcileApprove = new("ret.shift.approve");
}

public sealed class ProjectServiceRetailPermissionModule : IPermissionModule
{
    public string ModuleCode => "PRJ";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(ProjectServiceRetailPermissions.ProjectManage, "PRJ-01", "Manage projects, WBS, costs and billing", false),
        new(ProjectServiceRetailPermissions.ProjectApprove, "PRJ-02", "Approve project baselines and change orders", true),
        new(ProjectServiceRetailPermissions.ServiceManage, "SVC-02", "Manage installed assets, tickets, SLA and dispatch", false),
        new(ProjectServiceRetailPermissions.RetailOperate, "RET-02", "Operate POS shifts, sales, returns and offline sync", false),
        new(ProjectServiceRetailPermissions.RetailReconcileApprove, "RET-04", "Approve POS shift cash drawer reconciliation", true)
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record ProjectHeaderDto(Guid Id, string ProjectCode, string Name, string BillingModel, string BaselineBudget, string ActualCost, string BilledAmount, string RetentionPercent, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record ServiceTicketDto(Guid Id, string TicketNo, string InstalledAssetCode, string EntitlementKind, string Severity, int SlaMinutes, Guid? AssignedTechnicianId, string BillableAmount, string Status, long Version);
public sealed record PosShiftDto(Guid Id, string StoreCode, string RegisterCode, string ShiftNo, Guid CashierUserId, string OpeningFloat, string ExpectedCash, string? CountedCash, string VarianceAmount, string Status, Guid? ApprovedBy, long Version);
public sealed record PosSaleDto(Guid Id, Guid ShiftId, string ReceiptNo, string? OfflineSyncKey, string AmountDue, string TenderTotal, string RefundedAmount, string Status, long Version);
