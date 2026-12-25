using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.BudgetCostingHrm.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.BudgetCostingHrm.Application;

public interface IBudgetCostingHrmStore
{
    Task<IReadOnlyList<BudgetEnvelopeDto>> ListBudgetsAsync(int limit, CancellationToken ct);
    Task<BudgetEnvelopeDto?> GetBudgetAsync(Guid id, CancellationToken ct);
    Task InsertBudgetAsync(BudgetEnvelopeDto dto, decimal envelope, CancellationToken ct);
    Task UpdateBudgetAsync(BudgetEnvelopeDto dto, decimal committed, decimal actual, CancellationToken ct);
    Task<IReadOnlyList<CostLedgerDto>> ListCostLedgerAsync(string? periodYm, int limit, CancellationToken ct);
    Task InsertCostLedgerAsync(CostLedgerDto dto, decimal std, decimal act, decimal varAmt, decimal driver, Guid createdBy, CancellationToken ct);
    Task<IReadOnlyList<EmployeeDto>> ListEmployeesAsync(int limit, CancellationToken ct);
    Task<EmployeeDto?> GetEmployeeAsync(Guid id, CancellationToken ct);
    Task InsertEmployeeAsync(EmployeeDto dto, decimal leaveBal, decimal salary, Guid createdBy, CancellationToken ct);
    Task UpdateEmployeeLeaveAsync(Guid id, decimal leaveBal, long version, CancellationToken ct);
    Task<LeaveTimesheetDto?> GetLeaveTimesheetAsync(Guid id, CancellationToken ct);
    Task InsertLeaveTimesheetAsync(LeaveTimesheetDto dto, decimal qty, CancellationToken ct);
    Task UpdateLeaveTimesheetAsync(LeaveTimesheetDto dto, CancellationToken ct);
    Task<IReadOnlyList<PayrollRunDto>> ListPayrollRunsAsync(int limit, CancellationToken ct);
    Task<PayrollRunDto?> GetPayrollRunAsync(Guid id, CancellationToken ct);
    Task InsertPayrollRunAsync(PayrollRunDto dto, decimal gross, decimal pit, decimal insEmp, decimal insEr, decimal net, CancellationToken ct);
    Task UpdatePayrollRunAsync(PayrollRunDto dto, CancellationToken ct);
}

[Capability("BUD-01"), Capability("BUD-02"), Capability("BUD-03"), Capability("BUD-04"), Capability("BUD-05"), Capability("BUD-06")]
[Capability("CST-01"), Capability("CST-02"), Capability("CST-03"), Capability("CST-04"), Capability("CST-05"), Capability("CST-06")]
[Capability("HRM-01"), Capability("HRM-02"), Capability("HRM-03"), Capability("HRM-04"), Capability("HRM-05"), Capability("HRM-06"), Capability("HRM-07")]
[Capability("PAY-01"), Capability("PAY-02"), Capability("PAY-03"), Capability("PAY-04"), Capability("PAY-05"), Capability("PAY-06")]
public sealed class BudgetCostingHrmService(
    ITransactionRunner transactions, IBudgetCostingHrmStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<BudgetEnvelopeDto>> ListBudgetsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(BudgetCostingHrmPermissions.BudgetManage, ct).ConfigureAwait(false); return await store.ListBudgetsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<BudgetEnvelopeDto> CreateBudgetAsync(string budgetCode, int fiscalYear, string costCenterCode, string accountCode, string controlMode, bool isRestricted, string envelopeAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(BudgetCostingHrmPermissions.BudgetManage, ct).ConfigureAwait(false);
            if (controlMode is not ("warning" or "hard_stop")) throw Invalid("controlMode", "warning|hard_stop.");
            var env = NonNeg(envelopeAmount, "envelopeAmount");
            var dto = new BudgetEnvelopeDto(ids.NewId(), Text(budgetCode, "budgetCode", 64), fiscalYear, 1, Text(costCenterCode, "costCenterCode", 64), Text(accountCode, "accountCode", 32), controlMode, isRestricted, DecimalText.Format(env), "0", "0", "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertBudgetAsync(dto, env, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "bud.envelope", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<BudgetEnvelopeDto> ApproveBudgetAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(BudgetCostingHrmPermissions.BudgetApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetBudgetAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("budget"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "BUD-02 creator cannot self-approve budget."));
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdateBudgetAsync(next, NonNeg(cur.CommittedAmount, "c"), NonNeg(cur.ActualAmount, "a"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "bud.envelope", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<BudgetEnvelopeDto> CommitBudgetAsync(Guid id, long expectedVersion, string deltaAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(BudgetCostingHrmPermissions.BudgetManage, ct).ConfigureAwait(false);
            var cur = await store.GetBudgetAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("budget"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "approved") throw new ErpException(new ErpError("bud.not_approved", ErrorKind.Conflict, "Only approved budget can accept commitments."));
            var delta = Pos(deltaAmount, "deltaAmount");
            var nextCommitted = NonNeg(cur.CommittedAmount, "c") + delta;
            var actual = NonNeg(cur.ActualAmount, "a");
            var envelope = NonNeg(cur.EnvelopeAmount, "e");
            if (cur.ControlMode == "hard_stop" && nextCommitted + actual > envelope)
                throw new ErpException(new ErpError("bud.hard_stop_exceeded", ErrorKind.Conflict, "BUD-03 hard-stop blocks commitment exceeding budget envelope."));
            var next = cur with { CommittedAmount = DecimalText.Format(nextCommitted) };
            await store.UpdateBudgetAsync(next, nextCommitted, actual, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "bud.envelope", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<CostLedgerDto> RecordCostEntryAsync(string entryKind, string code, string periodYm, string standardCost, string actualCost, string driverQty, bool isSimulation, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(BudgetCostingHrmPermissions.CostingManage, ct).ConfigureAwait(false);
            var driver = Pos(driverQty, "driverQty");
            var std = NonNeg(standardCost, "standardCost");
            var act = NonNeg(actualCost, "actualCost");
            var variance = act - std;
            var status = isSimulation ? "simulated" : "posted";
            var dto = new CostLedgerDto(ids.NewId(), Text(entryKind, "entryKind", 32), Text(code, "code", 64), Text(periodYm, "periodYm", 7), DecimalText.Format(std), DecimalText.Format(act), DecimalText.Format(variance), DecimalText.Format(driver), isSimulation, status, 1);
            await store.InsertCostLedgerAsync(dto, std, act, variance, driver, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cst.ledger", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<EmployeeDto>> ListEmployeesAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(BudgetCostingHrmPermissions.HrmManage, ct).ConfigureAwait(false); return await store.ListEmployeesAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<EmployeeDto> CreateEmployeeAsync(string employeeCode, Guid personId, string fullName, string positionCode, Guid? managerEmployeeId, string leaveBalanceDays, string baseSalaryVnd, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(BudgetCostingHrmPermissions.HrmManage, ct).ConfigureAwait(false);
            var bal = NonNeg(leaveBalanceDays, "leaveBalanceDays");
            var sal = NonNeg(baseSalaryVnd, "baseSalaryVnd");
            var dto = new EmployeeDto(ids.NewId(), Text(employeeCode, "employeeCode", 64), personId, Text(fullName, "fullName", 200), Text(positionCode, "positionCode", 64), managerEmployeeId, "active", DecimalText.Format(bal), DecimalText.Format(sal), 1);
            await store.InsertEmployeeAsync(dto, bal, sal, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.employee", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<LeaveTimesheetDto> RequestLeaveOrTimesheetAsync(string recordKind, Guid employeeId, string periodYm, string quantity, string timezone, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(BudgetCostingHrmPermissions.HrmManage, ct).ConfigureAwait(false);
            var emp = await store.GetEmployeeAsync(employeeId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("employee"));
            var qty = Pos(quantity, "quantity");
            if (recordKind == "leave" && qty > NonNeg(emp.LeaveBalanceDays, "leaveBalanceDays"))
                throw new ErpException(new ErpError("hrm.leave.insufficient_balance", ErrorKind.Conflict, "HRM-04 leave request exceeds balance."));
            var dto = new LeaveTimesheetDto(ids.NewId(), recordKind, employeeId, Text(periodYm, "periodYm", 7), DecimalText.Format(qty), Text(timezone, "timezone", 64), "submitted", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertLeaveTimesheetAsync(dto, qty, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.leave_timesheet", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<LeaveTimesheetDto> ApproveLeaveOrTimesheetAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(BudgetCostingHrmPermissions.HrmApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetLeaveTimesheetAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("leave/timesheet"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "HRM-04/06 requester cannot self-approve."));
            if (cur.RecordKind == "leave")
            {
                var emp = await store.GetEmployeeAsync(cur.EmployeeId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("employee"));
                var rem = NonNeg(emp.LeaveBalanceDays, "bal") - Pos(cur.Quantity, "qty");
                if (rem < 0m) throw new ErpException(new ErpError("hrm.leave.insufficient_balance", ErrorKind.Conflict, "HRM-04 concurrent leave overdraw blocked."));
                await store.UpdateEmployeeLeaveAsync(emp.Id, rem, emp.Version, ct).ConfigureAwait(false);
            }
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdateLeaveTimesheetAsync(next, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "hrm.leave_timesheet", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<IReadOnlyList<PayrollRunDto>> ListPayrollRunsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(BudgetCostingHrmPermissions.PayrollRunManage, ct).ConfigureAwait(false); return await store.ListPayrollRunsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<PayrollRunDto> CreatePayrollRunAsync(string runCode, string periodYm, string grossTotal, string pitTotal, string insuranceEmployeeTotal, string insuranceEmployerTotal, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(BudgetCostingHrmPermissions.PayrollRunManage, ct).ConfigureAwait(false);
            var gross = NonNeg(grossTotal, "grossTotal");
            var pit = NonNeg(pitTotal, "pitTotal");
            var insEmp = NonNeg(insuranceEmployeeTotal, "insuranceEmployeeTotal");
            var insEr = NonNeg(insuranceEmployerTotal, "insuranceEmployerTotal");
            var net = gross - pit - insEmp;
            if (net < 0m) throw new ErpException(new ErpError("pay.run.negative_net", ErrorKind.Validation, "PAY-02 net pay cannot be negative."));
            var dto = new PayrollRunDto(ids.NewId(), Text(runCode, "runCode", 64), Text(periodYm, "periodYm", 7), DecimalText.Format(gross), DecimalText.Format(pit), DecimalText.Format(insEmp), DecimalText.Format(insEr), DecimalText.Format(net), "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertPayrollRunAsync(dto, gross, pit, insEmp, insEr, net, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "pay.run", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<PayrollRunDto> ApproveAndLockPayrollRunAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(BudgetCostingHrmPermissions.PayrollRunApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPayrollRunAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("payroll run"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status == "locked") throw new ErpException(new ErpError("pay.run.locked", ErrorKind.Conflict, "PAY-05 locked payroll run cannot be modified."));
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "PAY-05 processor cannot self-approve payroll run."));
            var next = cur with { Status = "locked", ApprovedBy = actor };
            await store.UpdatePayrollRunAsync(next, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("pay.run.locked", "pay.run", id, "PAY-05", cur.RunCode), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "pay.run", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("hrm.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static decimal Pos(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d > 0m ? d : throw Invalid(f, "> 0.");
    private static decimal NonNeg(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d >= 0m ? d : throw Invalid(f, ">= 0.");
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "hrm.input.invalid", m));
}
