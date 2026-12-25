using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.BudgetCostingHrm.Contracts;

[Capability("BUD-01"), Capability("BUD-02"), Capability("BUD-03"), Capability("BUD-04"), Capability("BUD-05"), Capability("BUD-06")]
[Capability("CST-01"), Capability("CST-02"), Capability("CST-03"), Capability("CST-04"), Capability("CST-05"), Capability("CST-06")]
[Capability("HRM-01"), Capability("HRM-02"), Capability("HRM-03"), Capability("HRM-04"), Capability("HRM-05"), Capability("HRM-06"), Capability("HRM-07")]
[Capability("PAY-01"), Capability("PAY-02"), Capability("PAY-03"), Capability("PAY-04"), Capability("PAY-05"), Capability("PAY-06")]
public static class BudgetCostingHrmPermissions
{
    public static readonly PermissionKey BudgetManage = new("bud.envelope.manage");
    public static readonly PermissionKey BudgetApprove = new("bud.envelope.approve");
    public static readonly PermissionKey CostingManage = new("cst.ledger.manage");
    public static readonly PermissionKey HrmManage = new("hrm.employee.manage");
    public static readonly PermissionKey HrmApprove = new("hrm.leave_timesheet.approve");
    public static readonly PermissionKey PayrollRunManage = new("pay.run.manage");
    public static readonly PermissionKey PayrollRunApprove = new("pay.run.approve");
    public static readonly PermissionKey PayrollPayslipView = new("pay.payslip.view");
}

public sealed class BudgetCostingHrmPermissionModule : IPermissionModule
{
    public string ModuleCode => "HRM";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(BudgetCostingHrmPermissions.BudgetManage, "BUD-01", "Create budgets, commitments and transfer requests", false),
        new(BudgetCostingHrmPermissions.BudgetApprove, "BUD-02", "Approve and freeze budget versions", true),
        new(BudgetCostingHrmPermissions.CostingManage, "CST-03", "Manage cost rollups, simulations and variances", false),
        new(BudgetCostingHrmPermissions.HrmManage, "HRM-01", "Manage employee records, contracts and self-service", true),
        new(BudgetCostingHrmPermissions.HrmApprove, "HRM-04", "Approve leave requests and timesheets", false),
        new(BudgetCostingHrmPermissions.PayrollRunManage, "PAY-02", "Prepare payroll runs and calculations", true),
        new(BudgetCostingHrmPermissions.PayrollRunApprove, "PAY-05", "Approve and lock payroll runs", true),
        new(BudgetCostingHrmPermissions.PayrollPayslipView, "PAY-04", "View scoped confidential payslips", true)
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record BudgetEnvelopeDto(Guid Id, string BudgetCode, int FiscalYear, int VersionNo, string CostCenterCode, string AccountCode, string ControlMode, bool IsRestricted, string EnvelopeAmount, string CommittedAmount, string ActualAmount, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record CostLedgerDto(Guid Id, string EntryKind, string Code, string PeriodYm, string StandardCost, string ActualCost, string VarianceAmount, string DriverQty, bool IsSimulation, string Status, long Version);
public sealed record EmployeeDto(Guid Id, string EmployeeCode, Guid PersonId, string FullName, string PositionCode, Guid? ManagerEmployeeId, string ContractStatus, string LeaveBalanceDays, string BaseSalaryVnd, long Version);
public sealed record LeaveTimesheetDto(Guid Id, string RecordKind, Guid EmployeeId, string PeriodYm, string Quantity, string Timezone, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record PayrollRunDto(Guid Id, string RunCode, string PeriodYm, string GrossTotal, string PitTotal, string InsuranceEmployeeTotal, string InsuranceEmployerTotal, string NetPayTotal, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
