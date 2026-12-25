using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpWave1Hrm.Application;

namespace Erp.Api.Modules.VerpWave1Hrm;

public sealed record CreateLeaveQuotaRuleRequest(string RuleCode, string RuleName, string BaseAnnualDays, int SeniorityStepYears, string SeniorityBonusDays, string MaxCarryoverDays);
public sealed record AdjustLeaveBalanceRequest(string EmployeeCode, int LeaveYear, string EntryKind, string DeltaDays, string? ReferenceNo, string? Note);
public sealed record CreateLeaveRequestBody(string RequestNo, string EmployeeCode, string LeaveType, DateOnly FromDate, DateOnly ToDate, string SessionMode, string? HandoverTo, string Reason);
public sealed record CreateOvertimeRequestBody(string RequestNo, string EmployeeCode, DateOnly WorkDate, string OtHours, string RateMultiplier, string Reason);
public sealed record CreateShiftConfigRequest(string ShiftCode, string ShiftName, string StartTime, string EndTime, int BreakMinutes, int LateGraceMinutes);
public sealed record CreateDailyTimesheetRequest(string EmployeeCode, DateOnly WorkDate, string ShiftCode, string? CheckIn, string? CheckOut, string WorkUnits, string? AbsenceCode);
public sealed record CreatePayrollAdditionRequest(string BillNo, string PeriodYm, string EmployeeCode, string BillKind, string AmountVnd, string? Note);

[Capability("HRM-02"), Capability("HRM-03"), Capability("HRM-04"), Capability("HRM-05"), Capability("PAY-02"), Capability("PAY-05")]
public static class VerpWave1HrmEndpoints
{
    public static RouteGroupBuilder MapCompanyVerpWave1Hrm(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/hrm-suite").WithTags("VerpWave1Hrm");

        g.MapGet("/leave-quota-rules", async (VerpWave1HrmService h, CancellationToken ct) =>
            TypedResults.Ok(await h.ListQuotaRulesAsync(ct).ConfigureAwait(false))).WithName("ListLeaveQuotaRules");
        g.MapPost("/leave-quota-rules", async (HttpContext http, VerpWave1HrmService h, CreateLeaveQuotaRuleRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateQuotaRuleAsync(b.RuleCode, b.RuleName, b.BaseAnnualDays, b.SeniorityStepYears, b.SeniorityBonusDays, b.MaxCarryoverDays, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateLeaveQuotaRule").RequireIdempotency("hrm.leave_quota.create").WithEntityVersion();

        g.MapGet("/leave-balances", async (VerpWave1HrmService h, string? employeeCode, CancellationToken ct) =>
            TypedResults.Ok(await h.ListBalanceLedgerAsync(employeeCode, ct).ConfigureAwait(false))).WithName("ListLeaveBalances");
        g.MapPost("/leave-balances", async (HttpContext http, VerpWave1HrmService h, AdjustLeaveBalanceRequest b, CancellationToken ct) =>
        {
            var r = await h.AdjustLeaveBalanceAsync(b.EmployeeCode, b.LeaveYear, b.EntryKind, b.DeltaDays, b.ReferenceNo, b.Note, ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("AdjustLeaveBalance").RequireIdempotency("hrm.leave_balance.adjust");

        g.MapGet("/leave-requests", async (VerpWave1HrmService h, CancellationToken ct) =>
            TypedResults.Ok(await h.ListLeaveRequestsAsync(ct).ConfigureAwait(false))).WithName("ListLeaveRequests");
        g.MapPost("/leave-requests", async (HttpContext http, VerpWave1HrmService h, CreateLeaveRequestBody b, CancellationToken ct) =>
        {
            var r = await h.CreateLeaveRequestAsync(b.RequestNo, b.EmployeeCode, b.LeaveType, b.FromDate, b.ToDate, b.SessionMode, b.HandoverTo, b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateLeaveRequest").RequireIdempotency("hrm.leave_request.create").WithEntityVersion();
        g.MapPost("/leave-requests/{id:guid}/approve", async (HttpContext http, VerpWave1HrmService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveLeaveRequestAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveLeaveRequest").RequireIdempotency("hrm.leave_request.approve").WithEntityVersion(true);
        g.MapPost("/leave-requests/{id:guid}/{action}", async (HttpContext http, VerpWave1HrmService h, Guid id, string action, CancellationToken ct) =>
        {
            var target = action == "reject" ? "rejected" : "cancelled";
            var r = await h.RejectOrCancelLeaveRequestAsync(id, http.Request.RequireIfMatch(), target, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("RejectOrCancelLeaveRequest").RequireIdempotency("hrm.leave_request.transition").WithEntityVersion(true);

        g.MapGet("/overtime-requests", async (VerpWave1HrmService h, CancellationToken ct) =>
            TypedResults.Ok(await h.ListOvertimeRequestsAsync(ct).ConfigureAwait(false))).WithName("ListOvertimeRequests");
        g.MapPost("/overtime-requests", async (HttpContext http, VerpWave1HrmService h, CreateOvertimeRequestBody b, CancellationToken ct) =>
        {
            var r = await h.CreateOvertimeRequestAsync(b.RequestNo, b.EmployeeCode, b.WorkDate, b.OtHours, b.RateMultiplier, b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateOvertimeRequest").RequireIdempotency("hrm.overtime.create").WithEntityVersion();
        g.MapPost("/overtime-requests/{id:guid}/approve", async (HttpContext http, VerpWave1HrmService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveOvertimeRequestAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveOvertimeRequest").RequireIdempotency("hrm.overtime.approve").WithEntityVersion(true);

        g.MapGet("/shifts", async (VerpWave1HrmService h, CancellationToken ct) =>
            TypedResults.Ok(await h.ListShiftConfigsAsync(ct).ConfigureAwait(false))).WithName("ListShiftConfigs");
        g.MapPost("/shifts", async (HttpContext http, VerpWave1HrmService h, CreateShiftConfigRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateShiftConfigAsync(b.ShiftCode, b.ShiftName, b.StartTime, b.EndTime, b.BreakMinutes, b.LateGraceMinutes, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateShiftConfig").RequireIdempotency("hrm.shift.create").WithEntityVersion();

        g.MapGet("/daily-timesheets", async (VerpWave1HrmService h, CancellationToken ct) =>
            TypedResults.Ok(await h.ListDailyTimesheetsAsync(ct).ConfigureAwait(false))).WithName("ListDailyTimesheets");
        g.MapPost("/daily-timesheets", async (HttpContext http, VerpWave1HrmService h, CreateDailyTimesheetRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateDailyTimesheetAsync(b.EmployeeCode, b.WorkDate, b.ShiftCode, b.CheckIn, b.CheckOut, b.WorkUnits, b.AbsenceCode, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateDailyTimesheet").RequireIdempotency("hrm.daily_timesheet.create").WithEntityVersion();
        g.MapPost("/daily-timesheets/aggregate", async (VerpWave1HrmService h, string periodYm, string employeeCode, CancellationToken ct) =>
            TypedResults.Ok(new { aggregatedDays = await h.AggregateDailyTimesheetsAsync(periodYm, employeeCode, ct).ConfigureAwait(false) }))
            .WithName("AggregateDailyTimesheets").RequireIdempotency("hrm.daily_timesheet.aggregate");

        g.MapGet("/payroll-additions", async (VerpWave1HrmService h, CancellationToken ct) =>
            TypedResults.Ok(await h.ListPayrollAdditionsAsync(ct).ConfigureAwait(false))).WithName("ListPayrollAdditions");
        g.MapPost("/payroll-additions", async (HttpContext http, VerpWave1HrmService h, CreatePayrollAdditionRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePayrollAdditionAsync(b.BillNo, b.PeriodYm, b.EmployeeCode, b.BillKind, b.AmountVnd, b.Note, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreatePayrollAddition").RequireIdempotency("pay.addition.create").WithEntityVersion();
        g.MapPost("/payroll-additions/{id:guid}/approve", async (HttpContext http, VerpWave1HrmService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApprovePayrollAdditionAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApprovePayrollAddition").RequireIdempotency("pay.addition.approve").WithEntityVersion(true);

        g.MapGet("/my-payslips", async (VerpWave1HrmService h, string? employeeCode, int? year, CancellationToken ct) =>
            TypedResults.Ok(await h.GetEssSummaryAsync(employeeCode ?? "NV-001", year ?? DateTime.UtcNow.Year, ct).ConfigureAwait(false))).WithName("GetMyPayslipSummary");

        return company;
    }
}
