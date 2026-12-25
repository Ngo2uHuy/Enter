using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpWave1Hrm.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.VerpWave1Hrm.Application;

public interface IVerpWave1HrmStore
{
    Task<IReadOnlyList<LeaveQuotaRuleDto>> ListQuotaRulesAsync(CancellationToken ct);
    Task InsertQuotaRuleAsync(LeaveQuotaRuleDto d, decimal baseDays, decimal bonusDays, decimal carryDays, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<LeaveBalanceEntryDto>> ListBalanceLedgerAsync(string? employeeCode, CancellationToken ct);
    Task<decimal> GetCurrentLeaveBalanceAsync(string employeeCode, int leaveYear, CancellationToken ct);
    Task InsertBalanceEntryAsync(LeaveBalanceEntryDto d, decimal delta, decimal balAfter, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<LeaveRequestDto>> ListLeaveRequestsAsync(CancellationToken ct);
    Task<LeaveRequestDto?> GetLeaveRequestAsync(Guid id, CancellationToken ct);
    Task<bool> HasOverlappingLeaveAsync(string employeeCode, DateOnly fromDate, DateOnly toDate, CancellationToken ct);
    Task InsertLeaveRequestAsync(LeaveRequestDto d, decimal days, CancellationToken ct);
    Task UpdateLeaveRequestAsync(Guid id, string status, Guid? approvedBy, long version, CancellationToken ct);
    Task<IReadOnlyList<OvertimeRequestDto>> ListOvertimeRequestsAsync(CancellationToken ct);
    Task<OvertimeRequestDto?> GetOvertimeRequestAsync(Guid id, CancellationToken ct);
    Task InsertOvertimeRequestAsync(OvertimeRequestDto d, decimal hours, decimal rate, decimal weighted, CancellationToken ct);
    Task UpdateOvertimeRequestAsync(Guid id, string status, Guid approvedBy, long version, CancellationToken ct);
    Task<IReadOnlyList<ShiftConfigDto>> ListShiftConfigsAsync(CancellationToken ct);
    Task InsertShiftConfigAsync(ShiftConfigDto d, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<DailyTimesheetDto>> ListDailyTimesheetsAsync(CancellationToken ct);
    Task InsertDailyTimesheetAsync(DailyTimesheetDto d, decimal units, Guid actor, CancellationToken ct);
    Task<int> AggregateDailyTimesheetsToMonthlyAsync(string periodYm, string employeeCode, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<PayrollAdditionBillDto>> ListPayrollAdditionsAsync(CancellationToken ct);
    Task<PayrollAdditionBillDto?> GetPayrollAdditionAsync(Guid id, CancellationToken ct);
    Task InsertPayrollAdditionAsync(PayrollAdditionBillDto d, decimal amount, CancellationToken ct);
    Task UpdatePayrollAdditionAsync(Guid id, string status, Guid approvedBy, long version, CancellationToken ct);
}

public static class VerpHrmLeaveMath
{
    public static decimal ComputeAnnualEntitlement(decimal baseAnnualDays, int yearsOfService, int seniorityStepYears, decimal seniorityBonusDays)
    {
        if (baseAnnualDays < 0m || seniorityStepYears < 1 || seniorityBonusDays < 0m || yearsOfService < 0)
            throw new ErpException(PlatformErrors.InvalidField("baseAnnualDays", "hrm.leave_quota.invalid", "Invalid annual leave quota rule."));
        return RoundingPolicy.Default.Round(baseAnnualDays + ((yearsOfService / seniorityStepYears) * seniorityBonusDays), 2);
    }

    public static decimal ComputeLeaveDays(DateOnly fromDate, DateOnly toDate, string sessionMode)
    {
        if (toDate < fromDate)
            throw new ErpException(PlatformErrors.InvalidField("toDate", "hrm.leave_request.invalid_dates", "End date must be >= start date."));
        if (sessionMode is "am" or "pm")
        {
            if (fromDate != toDate)
                throw new ErpException(PlatformErrors.InvalidField("sessionMode", "hrm.leave_request.half_day_single_date", "Half-day leave must be a single date."));
            return 0.5m;
        }
        if (sessionMode != "full")
            throw new ErpException(PlatformErrors.InvalidField("sessionMode", "hrm.leave_request.invalid_session", "Session mode must be full, am, or pm."));
        return (toDate.DayNumber - fromDate.DayNumber) + 1m;
    }

    public static decimal ComputeWeightedOvertimeHours(decimal otHours, decimal rateMultiplier)
    {
        if (otHours <= 0m || otHours > 16m)
            throw new ErpException(PlatformErrors.InvalidField("otHours", "hrm.overtime.invalid_hours", "OT hours must be in (0, 16]."));
        if (rateMultiplier is not (1.5m or 2.0m or 3.0m))
            throw new ErpException(PlatformErrors.InvalidField("rateMultiplier", "hrm.overtime.invalid_rate", "Rate multiplier must be 1.5, 2.0, or 3.0."));
        return RoundingPolicy.Default.Round(RoundingPolicy.Multiply(otHours, rateMultiplier, "ot"), 2);
    }

    public static bool IsMissingPunch(string? checkIn, string? checkOut, string? absenceCode) =>
        string.IsNullOrWhiteSpace(absenceCode) && (string.IsNullOrWhiteSpace(checkIn) || string.IsNullOrWhiteSpace(checkOut));
}

[Capability("HRM-02"), Capability("HRM-03"), Capability("HRM-04"), Capability("HRM-05"), Capability("PAY-02"), Capability("PAY-05")]
public sealed class VerpWave1HrmService(
    ITransactionRunner transactions, IVerpWave1HrmStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<LeaveQuotaRuleDto>> ListQuotaRulesAsync(CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.LeaveQuotaManage, ct).ConfigureAwait(false); return await store.ListQuotaRulesAsync(ct).ConfigureAwait(false); }, ct0);

    public Task<LeaveQuotaRuleDto> CreateQuotaRuleAsync(string ruleCode, string ruleName, string baseAnnualDays, int seniorityStepYears, string seniorityBonusDays, string maxCarryoverDays, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.LeaveQuotaManage, ct).ConfigureAwait(false);
            var b = ParseDec(baseAnnualDays, "baseAnnualDays"); var sb = ParseDec(seniorityBonusDays, "seniorityBonusDays"); var mc = ParseDec(maxCarryoverDays, "maxCarryoverDays");
            _ = VerpHrmLeaveMath.ComputeAnnualEntitlement(b, 0, seniorityStepYears, sb);
            var dto = new LeaveQuotaRuleDto(ids.NewId(), ruleCode.Trim(), ruleName.Trim(), DecimalText.Format(b), seniorityStepYears, DecimalText.Format(sb), DecimalText.Format(mc), true, 1);
            await store.InsertQuotaRuleAsync(dto, b, sb, mc, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<LeaveBalanceEntryDto>> ListBalanceLedgerAsync(string? employeeCode, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.LeaveQuotaManage, ct).ConfigureAwait(false); return await store.ListBalanceLedgerAsync(employeeCode, ct).ConfigureAwait(false); }, ct0);

    public Task<LeaveBalanceEntryDto> AdjustLeaveBalanceAsync(string employeeCode, int leaveYear, string entryKind, string deltaDays, string? referenceNo, string? note, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.LeaveQuotaManage, ct).ConfigureAwait(false);
            var delta = ParseDec(deltaDays, "deltaDays");
            var cur = await store.GetCurrentLeaveBalanceAsync(employeeCode.Trim(), leaveYear, ct).ConfigureAwait(false);
            var next = RoundingPolicy.Default.Round(cur + delta, 2);
            if (next < 0m) throw new ErpException(new ErpError("hrm.leave_balance.insufficient", ErrorKind.Validation, "Insufficient leave balance."));
            var dto = new LeaveBalanceEntryDto(ids.NewId(), employeeCode.Trim(), leaveYear, entryKind, DecimalText.Format(delta), DecimalText.Format(next), referenceNo, note, DateTimeOffset.UtcNow);
            await store.InsertBalanceEntryAsync(dto, delta, next, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<LeaveRequestDto>> ListLeaveRequestsAsync(CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.LeaveRequestCreate, ct).ConfigureAwait(false); return await store.ListLeaveRequestsAsync(ct).ConfigureAwait(false); }, ct0);

    public Task<LeaveRequestDto> CreateLeaveRequestAsync(string requestNo, string employeeCode, string leaveType, DateOnly fromDate, DateOnly toDate, string sessionMode, string? handoverTo, string reason, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.LeaveRequestCreate, ct).ConfigureAwait(false);
            if (leaveType is not ("P" or "Ro" or "Om" or "TS" or "CH"))
                throw new ErpException(PlatformErrors.InvalidField("leaveType", "hrm.leave_request.invalid_type", "Leave type must be P, Ro, Om, TS, or CH."));
            var days = VerpHrmLeaveMath.ComputeLeaveDays(fromDate, toDate, sessionMode);
            if (await store.HasOverlappingLeaveAsync(employeeCode.Trim(), fromDate, toDate, ct).ConfigureAwait(false))
                throw new ErpException(new ErpError("hrm.leave_request.overlap", ErrorKind.Conflict, "Leave dates overlap with an existing submitted or approved request."));
            if (leaveType == "P")
            {
                var bal = await store.GetCurrentLeaveBalanceAsync(employeeCode.Trim(), fromDate.Year, ct).ConfigureAwait(false);
                if (bal < days) throw new ErpException(new ErpError("hrm.leave_balance.insufficient", ErrorKind.Validation, $"Remaining leave balance ({bal:0.##}) is less than requested ({days:0.##})."));
            }
            var dto = new LeaveRequestDto(ids.NewId(), requestNo.Trim(), employeeCode.Trim(), leaveType, fromDate, toDate, sessionMode, DecimalText.Format(days), handoverTo, reason.Trim(), "submitted", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertLeaveRequestAsync(dto, days, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<LeaveRequestDto> ApproveLeaveRequestAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.LeaveRequestApprove, ct).ConfigureAwait(false);
            var req = await store.GetLeaveRequestAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("LeaveRequest"));
            if (req.Status is not ("draft" or "submitted")) throw new ErpException(new ErpError("hrm.leave_request.invalid_state", ErrorKind.Conflict, "Only draft/submitted leave requests can be approved."));
            var actor = scopes.Current.RequiredUser.Value;
            if (req.CreatedBy == actor) throw new ErpException(new ErpError("hrm.leave_request.sod_violation", ErrorKind.Forbidden, "Approver must differ from creator (SoD)."));
            if (req.LeaveType == "P")
            {
                var days = ParseDec(req.LeaveDays, "leaveDays");
                var bal = await store.GetCurrentLeaveBalanceAsync(req.EmployeeCode, req.FromDate.Year, ct).ConfigureAwait(false);
                if (bal < days) throw new ErpException(new ErpError("hrm.leave_balance.insufficient", ErrorKind.Validation, "Insufficient leave balance on approval."));
                var next = RoundingPolicy.Default.Round(bal - days, 2);
                var entry = new LeaveBalanceEntryDto(ids.NewId(), req.EmployeeCode, req.FromDate.Year, "deduction", DecimalText.Format(-days), DecimalText.Format(next), req.RequestNo, "Leave approved", DateTimeOffset.UtcNow);
                await store.InsertBalanceEntryAsync(entry, -days, next, actor, ct).ConfigureAwait(false);
            }
            await store.UpdateLeaveRequestAsync(id, "approved", actor, expectedVersion, ct).ConfigureAwait(false);
            var updated = req with { Status = "approved", ApprovedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "hrm.record", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, ct0);

    public Task<LeaveRequestDto> RejectOrCancelLeaveRequestAsync(Guid id, long expectedVersion, string targetStatus, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            if (targetStatus == "rejected") await permissions.RequireAsync(VerpWave1HrmPermissions.LeaveRequestApprove, ct).ConfigureAwait(false);
            else await permissions.RequireAsync(VerpWave1HrmPermissions.LeaveRequestCreate, ct).ConfigureAwait(false);
            if (targetStatus is not ("rejected" or "cancelled"))
                throw new ErpException(PlatformErrors.InvalidField("status", "hrm.leave_request.invalid_state", "Target status must be rejected or cancelled."));
            var req = await store.GetLeaveRequestAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("LeaveRequest"));
            var actor = scopes.Current.RequiredUser.Value;
            if (targetStatus == "rejected" && req.CreatedBy == actor)
                throw new ErpException(new ErpError("hrm.leave_request.sod_violation", ErrorKind.Forbidden, "Rejecter must differ from creator (SoD)."));
            // Refund annual leave balance automatically if cancelling an already-approved paid leave (P)
            if (targetStatus == "cancelled" && req.Status == "approved" && req.LeaveType == "P")
            {
                var days = ParseDec(req.LeaveDays, "leaveDays");
                var bal = await store.GetCurrentLeaveBalanceAsync(req.EmployeeCode, req.FromDate.Year, ct).ConfigureAwait(false);
                var next = RoundingPolicy.Default.Round(bal + days, 2);
                var entry = new LeaveBalanceEntryDto(ids.NewId(), req.EmployeeCode, req.FromDate.Year, "refund", DecimalText.Format(days), DecimalText.Format(next), req.RequestNo, "Hoàn phép do hủy đơn đã duyệt", DateTimeOffset.UtcNow);
                await store.InsertBalanceEntryAsync(entry, days, next, actor, ct).ConfigureAwait(false);
            }
            await store.UpdateLeaveRequestAsync(id, targetStatus, targetStatus == "rejected" ? actor : req.ApprovedBy, expectedVersion, ct).ConfigureAwait(false);
            var updated = req with { Status = targetStatus, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "hrm.record", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, ct0);

    public Task<IReadOnlyList<OvertimeRequestDto>> ListOvertimeRequestsAsync(CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.OvertimeManage, ct).ConfigureAwait(false); return await store.ListOvertimeRequestsAsync(ct).ConfigureAwait(false); }, ct0);

    public Task<OvertimeRequestDto> CreateOvertimeRequestAsync(string requestNo, string employeeCode, DateOnly workDate, string otHours, string rateMultiplier, string reason, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.OvertimeManage, ct).ConfigureAwait(false);
            var h = ParseDec(otHours, "otHours"); var rate = ParseDec(rateMultiplier, "rateMultiplier");
            var w = VerpHrmLeaveMath.ComputeWeightedOvertimeHours(h, rate);
            var dto = new OvertimeRequestDto(ids.NewId(), requestNo.Trim(), employeeCode.Trim(), workDate, DecimalText.Format(h), DecimalText.Format(rate), DecimalText.Format(w), reason.Trim(), "submitted", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertOvertimeRequestAsync(dto, h, rate, w, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<OvertimeRequestDto> ApproveOvertimeRequestAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.OvertimeApprove, ct).ConfigureAwait(false);
            var req = await store.GetOvertimeRequestAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("OvertimeRequest"));
            var actor = scopes.Current.RequiredUser.Value;
            if (req.CreatedBy == actor) throw new ErpException(new ErpError("hrm.overtime.sod_violation", ErrorKind.Forbidden, "OT approver must differ from creator (SoD)."));
            await store.UpdateOvertimeRequestAsync(id, "approved", actor, expectedVersion, ct).ConfigureAwait(false);
            var updated = req with { Status = "approved", ApprovedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "hrm.record", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, ct0);

    public Task<IReadOnlyList<ShiftConfigDto>> ListShiftConfigsAsync(CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.ShiftTimesheetManage, ct).ConfigureAwait(false); return await store.ListShiftConfigsAsync(ct).ConfigureAwait(false); }, ct0);

    public Task<ShiftConfigDto> CreateShiftConfigAsync(string shiftCode, string shiftName, string startTime, string endTime, int breakMinutes, int lateGraceMinutes, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.ShiftTimesheetManage, ct).ConfigureAwait(false);
            var dto = new ShiftConfigDto(ids.NewId(), shiftCode.Trim(), shiftName.Trim(), startTime, endTime, breakMinutes, lateGraceMinutes, true, 1);
            await store.InsertShiftConfigAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<DailyTimesheetDto>> ListDailyTimesheetsAsync(CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.ShiftTimesheetManage, ct).ConfigureAwait(false); return await store.ListDailyTimesheetsAsync(ct).ConfigureAwait(false); }, ct0);

    public Task<DailyTimesheetDto> CreateDailyTimesheetAsync(string employeeCode, DateOnly workDate, string shiftCode, string? checkIn, string? checkOut, string workUnits, string? absenceCode, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.ShiftTimesheetManage, ct).ConfigureAwait(false);
            var u = ParseDec(workUnits, "workUnits");
            var missing = VerpHrmLeaveMath.IsMissingPunch(checkIn, checkOut, absenceCode);
            var dto = new DailyTimesheetDto(ids.NewId(), employeeCode.Trim(), workDate, shiftCode.Trim(), checkIn, checkOut, DecimalText.Format(u), missing, absenceCode, 1);
            await store.InsertDailyTimesheetAsync(dto, u, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<int> AggregateDailyTimesheetsAsync(string periodYm, string employeeCode, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.ShiftTimesheetManage, ct).ConfigureAwait(false);
            return await store.AggregateDailyTimesheetsToMonthlyAsync(periodYm.Trim(), employeeCode.Trim(), scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
        }, ct0);

    public Task<IReadOnlyList<PayrollAdditionBillDto>> ListPayrollAdditionsAsync(CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.PayrollAdditionManage, ct).ConfigureAwait(false); return await store.ListPayrollAdditionsAsync(ct).ConfigureAwait(false); }, ct0);

    public Task<PayrollAdditionBillDto> CreatePayrollAdditionAsync(string billNo, string periodYm, string employeeCode, string billKind, string amountVnd, string? note, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.PayrollAdditionManage, ct).ConfigureAwait(false);
            var amt = ParseDec(amountVnd, "amountVnd");
            if (amt <= 0m) throw new ErpException(PlatformErrors.InvalidField("amountVnd", "pay.addition.invalid_amount", "Amount must be > 0."));
            var dto = new PayrollAdditionBillDto(ids.NewId(), billNo.Trim(), periodYm.Trim(), employeeCode.Trim(), billKind, DecimalText.Format(amt), note, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertPayrollAdditionAsync(dto, amt, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<PayrollAdditionBillDto> ApprovePayrollAdditionAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.PayrollAdditionManage, ct).ConfigureAwait(false);
            var bill = await store.GetPayrollAdditionAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("PayrollAdditionBill"));
            var actor = scopes.Current.RequiredUser.Value;
            if (bill.CreatedBy == actor) throw new ErpException(new ErpError("pay.addition.sod_violation", ErrorKind.Forbidden, "Approver must differ from creator (SoD)."));
            await store.UpdatePayrollAdditionAsync(id, "approved", actor, expectedVersion, ct).ConfigureAwait(false);
            var updated = bill with { Status = "approved", ApprovedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "hrm.record", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, ct0);

    public Task<EssPayslipSummaryDto> GetEssSummaryAsync(string employeeCode, int year, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave1HrmPermissions.PayrollMyPayslipView, ct).ConfigureAwait(false);
            var bal = await store.GetCurrentLeaveBalanceAsync(employeeCode.Trim(), year, ct).ConfigureAwait(false);
            var leaves = await store.ListLeaveRequestsAsync(ct).ConfigureAwait(false);
            var pending = leaves.Count(x => x.EmployeeCode == employeeCode.Trim() && x.Status is "draft" or "submitted");
            var bills = await store.ListPayrollAdditionsAsync(ct).ConfigureAwait(false);
            var empBills = bills.Where(x => x.EmployeeCode == employeeCode.Trim() && x.Status is "approved" or "posted").ToList();
            var adds = empBills.Where(x => x.BillKind is "bonus" or "allowance").Sum(x => ParseDec(x.AmountVnd, "amount"));
            var deds = empBills.Where(x => x.BillKind is "deduction" or "advance").Sum(x => ParseDec(x.AmountVnd, "amount"));
            return new EssPayslipSummaryDto(employeeCode.Trim(), DecimalText.Format(bal), pending, DecimalText.Format(RoundingPolicy.Default.Round(adds, 2)), DecimalText.Format(RoundingPolicy.Default.Round(deds, 2)));
        }, ct0);

    private void RequireCompany() { _ = scopes.Current.RequiredTenant; _ = scopes.Current.RequiredCompany; }
    private static decimal ParseDec(string raw, string field) =>
        DecimalText.TryParse(raw, 8, 20, out var d) ? d : throw new ErpException(PlatformErrors.InvalidField(field, "platform.invalid_decimal", "Invalid decimal value."));
}
