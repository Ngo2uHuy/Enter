using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.VerpWave1Hrm.Contracts;

[Capability("HRM-02"), Capability("HRM-03"), Capability("HRM-04"), Capability("HRM-05"), Capability("PAY-02"), Capability("PAY-05")]
public static class VerpWave1HrmPermissions
{
    public static readonly PermissionKey LeaveQuotaManage = new("hrm.leave_quota.manage");
    public static readonly PermissionKey LeaveRequestCreate = new("hrm.leave_request.create");
    public static readonly PermissionKey LeaveRequestApprove = new("hrm.leave_request.approve");
    public static readonly PermissionKey OvertimeManage = new("hrm.overtime.manage");
    public static readonly PermissionKey OvertimeApprove = new("hrm.overtime.approve");
    public static readonly PermissionKey ShiftTimesheetManage = new("hrm.shift_timesheet.manage");
    public static readonly PermissionKey PayrollAdditionManage = new("pay.addition.manage");
    public static readonly PermissionKey PayrollMyPayslipView = new("pay.my_payslip.view");
}

public sealed class VerpWave1HrmPermissionModule : IPermissionModule
{
    public string ModuleCode => "HRM";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(VerpWave1HrmPermissions.LeaveQuotaManage, "HRM-02", "Manage annual leave quota rules and balances", false),
        new(VerpWave1HrmPermissions.LeaveRequestCreate, "HRM-02", "Create and view employee leave requests", false),
        new(VerpWave1HrmPermissions.LeaveRequestApprove, "HRM-02", "Approve employee leave requests with SoD", true),
        new(VerpWave1HrmPermissions.OvertimeManage, "HRM-03", "Create and view overtime requests", false),
        new(VerpWave1HrmPermissions.OvertimeApprove, "HRM-03", "Approve overtime requests with SoD", true),
        new(VerpWave1HrmPermissions.ShiftTimesheetManage, "HRM-04", "Manage work shifts and daily timesheets", false),
        new(VerpWave1HrmPermissions.PayrollAdditionManage, "PAY-02", "Manage payroll period bonuses, allowances, and deductions", true),
        new(VerpWave1HrmPermissions.PayrollMyPayslipView, "PAY-05", "View own employee payslips and leave balance (ESS)", false),
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record LeaveQuotaRuleDto(Guid Id, string RuleCode, string RuleName, string BaseAnnualDays, int SeniorityStepYears, string SeniorityBonusDays, string MaxCarryoverDays, bool IsActive, long Version);
public sealed record LeaveBalanceEntryDto(Guid Id, string EmployeeCode, int LeaveYear, string EntryKind, string DeltaDays, string BalanceAfter, string? ReferenceNo, string? Note, DateTimeOffset CreatedAt);
public sealed record LeaveRequestDto(Guid Id, string RequestNo, string EmployeeCode, string LeaveType, DateOnly FromDate, DateOnly ToDate, string SessionMode, string LeaveDays, string? HandoverTo, string Reason, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record OvertimeRequestDto(Guid Id, string RequestNo, string EmployeeCode, DateOnly WorkDate, string OtHours, string RateMultiplier, string WeightedHours, string Reason, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record ShiftConfigDto(Guid Id, string ShiftCode, string ShiftName, string StartTime, string EndTime, int BreakMinutes, int LateGraceMinutes, bool IsActive, long Version);
public sealed record DailyTimesheetDto(Guid Id, string EmployeeCode, DateOnly WorkDate, string ShiftCode, string? CheckIn, string? CheckOut, string WorkUnits, bool MissingPunch, string? AbsenceCode, long Version);
public sealed record PayrollAdditionBillDto(Guid Id, string BillNo, string PeriodYm, string EmployeeCode, string BillKind, string AmountVnd, string? Note, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record EssPayslipSummaryDto(string EmployeeCode, string CurrentLeaveBalanceDays, int PendingLeaveRequests, string ApprovedAdditionsVnd, string ApprovedDeductionsVnd);
