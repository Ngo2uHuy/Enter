using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.BudgetCostingHrm.Application;

namespace Erp.Api.Modules.BudgetCostingHrm;

public sealed record CreateBudgetRequest(string BudgetCode, int FiscalYear, string CostCenterCode, string AccountCode, string ControlMode, bool IsRestricted, string EnvelopeAmount);
public sealed record CommitBudgetRequest(string DeltaAmount);
public sealed record RecordCostEntryRequest(string EntryKind, string Code, string PeriodYm, string StandardCost, string ActualCost, string DriverQty, bool IsSimulation);
public sealed record CreateEmployeeRequest(string EmployeeCode, Guid PersonId, string FullName, string PositionCode, Guid? ManagerEmployeeId, string LeaveBalanceDays, string BaseSalaryVnd);
public sealed record CreateLeaveTimesheetRequest(string RecordKind, Guid EmployeeId, string PeriodYm, string Quantity, string Timezone);
public sealed record CreatePayrollRunRequest(string RunCode, string PeriodYm, string GrossTotal, string PitTotal, string InsuranceEmployeeTotal, string InsuranceEmployerTotal);

[Capability("BUD-01"), Capability("CST-03"), Capability("HRM-01"), Capability("PAY-02")]
public static class BudgetCostingHrmEndpoints
{
    public static RouteGroupBuilder MapCompanyBudgetCostingHrm(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/bud-cst-hrm").WithTags("BudgetCostingHrm");
        g.MapGet("/budgets", async (BudgetCostingHrmService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListBudgetsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListBudgets");
        g.MapPost("/budgets", async (HttpContext http, BudgetCostingHrmService h, CreateBudgetRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateBudgetAsync(b.BudgetCode, b.FiscalYear, b.CostCenterCode, b.AccountCode, b.ControlMode, b.IsRestricted, b.EnvelopeAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateBudget").RequireIdempotency("bud.envelope.create").WithEntityVersion();
        g.MapPost("/budgets/{id:guid}/approve", async (HttpContext http, BudgetCostingHrmService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveBudgetAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveBudget").RequireIdempotency("bud.envelope.approve").WithEntityVersion(true);
        g.MapPost("/budgets/{id:guid}/commit", async (HttpContext http, BudgetCostingHrmService h, Guid id, CommitBudgetRequest b, CancellationToken ct) =>
        {
            var r = await h.CommitBudgetAsync(id, http.Request.RequireIfMatch(), b.DeltaAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("CommitBudget").RequireIdempotency("bud.envelope.commit").WithEntityVersion(true);

        g.MapPost("/costing", async (HttpContext http, BudgetCostingHrmService h, RecordCostEntryRequest b, CancellationToken ct) =>
        {
            var r = await h.RecordCostEntryAsync(b.EntryKind, b.Code, b.PeriodYm, b.StandardCost, b.ActualCost, b.DriverQty, b.IsSimulation, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RecordCostEntry").RequireIdempotency("cst.ledger.create").WithEntityVersion();

        g.MapGet("/employees", async (BudgetCostingHrmService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListEmployeesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListEmployees");
        g.MapPost("/employees", async (HttpContext http, BudgetCostingHrmService h, CreateEmployeeRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateEmployeeAsync(b.EmployeeCode, b.PersonId, b.FullName, b.PositionCode, b.ManagerEmployeeId, b.LeaveBalanceDays, b.BaseSalaryVnd, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateEmployee").RequireIdempotency("hrm.employee.create").WithEntityVersion();
        g.MapPost("/leave-timesheets", async (HttpContext http, BudgetCostingHrmService h, CreateLeaveTimesheetRequest b, CancellationToken ct) =>
        {
            var r = await h.RequestLeaveOrTimesheetAsync(b.RecordKind, b.EmployeeId, b.PeriodYm, b.Quantity, b.Timezone, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RequestLeaveOrTimesheet").RequireIdempotency("hrm.leave_timesheet.create").WithEntityVersion();
        g.MapPost("/leave-timesheets/{id:guid}/approve", async (HttpContext http, BudgetCostingHrmService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveLeaveOrTimesheetAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveLeaveOrTimesheet").RequireIdempotency("hrm.leave_timesheet.approve").WithEntityVersion(true);

        g.MapGet("/payroll-runs", async (BudgetCostingHrmService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPayrollRunsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPayrollRuns");
        g.MapPost("/payroll-runs", async (HttpContext http, BudgetCostingHrmService h, CreatePayrollRunRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePayrollRunAsync(b.RunCode, b.PeriodYm, b.GrossTotal, b.PitTotal, b.InsuranceEmployeeTotal, b.InsuranceEmployerTotal, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreatePayrollRun").RequireIdempotency("pay.run.create").WithEntityVersion();
        g.MapPost("/payroll-runs/{id:guid}/approve-lock", async (HttpContext http, BudgetCostingHrmService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAndLockPayrollRunAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveLockPayrollRun").RequireIdempotency("pay.run.approve").WithEntityVersion(true);
        return company;
    }
}
