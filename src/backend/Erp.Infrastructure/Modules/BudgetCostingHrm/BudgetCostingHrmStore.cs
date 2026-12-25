using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.BudgetCostingHrm.Application;
using Erp.Core.Modules.BudgetCostingHrm.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.BudgetCostingHrm;

public sealed class BudgetCostingHrmStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IBudgetCostingHrmStore
{
    public async Task<IReadOnlyList<BudgetEnvelopeDto>> ListBudgetsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,budget_code,fiscal_year,version_no,cost_center_code,account_code,control_mode,is_restricted,envelope_amount,committed_amount,actual_amount,status,created_by,approved_by,row_version FROM budget.budget_envelope WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadBudget, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<BudgetEnvelopeDto?> GetBudgetAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,budget_code,fiscal_year,version_no,cost_center_code,account_code,control_mode,is_restricted,envelope_amount,committed_amount,actual_amount,status,created_by,approved_by,row_version FROM budget.budget_envelope WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadBudget, ct, C(new SqlParam("id", id)));
    public Task InsertBudgetAsync(BudgetEnvelopeDto d, decimal env, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO budget.budget_envelope (tenant_id,company_id,id,budget_code,fiscal_year,version_no,cost_center_code,account_code,control_mode,is_restricted,envelope_amount,status,created_by) VALUES (@tenant,@company,@id,@bc,@fy,@vn,@cc,@ac,@cm,@ir,@ea,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("bc", d.BudgetCode), new SqlParam("fy", d.FiscalYear), new SqlParam("vn", d.VersionNo), new SqlParam("cc", d.CostCenterCode), new SqlParam("ac", d.AccountCode), new SqlParam("cm", d.ControlMode), new SqlParam("ir", d.IsRestricted), new SqlParam("ea", env, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateBudgetAsync(BudgetEnvelopeDto d, decimal committed, decimal actual, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE budget.budget_envelope SET committed_amount=@ca,actual_amount=@aa,status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("ca", committed, NpgsqlDbType.Numeric), new SqlParam("aa", actual, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<CostLedgerDto>> ListCostLedgerAsync(string? periodYm, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,entry_kind,code,period_ym,standard_cost,actual_cost,variance_amount,driver_qty,is_simulation,status,row_version FROM costing.cost_ledger WHERE tenant_id=@tenant AND company_id=@company AND (@ym::text IS NULL OR period_ym=@ym) ORDER BY created_at DESC LIMIT @lim",
            r => new CostLedgerDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetBoolean(8), r.GetString(9), r.GetInt64(10)), ct, C(SqlParam.Text("ym", periodYm), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertCostLedgerAsync(CostLedgerDto d, decimal std, decimal act, decimal varAmt, decimal driver, Guid createdBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO costing.cost_ledger (tenant_id,company_id,id,entry_kind,code,period_ym,standard_cost,actual_cost,variance_amount,driver_qty,is_simulation,status,created_by) VALUES (@tenant,@company,@id,@ek,@cd,@ym,@sc,@ac,@va,@dq,@sim,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ek", d.EntryKind), new SqlParam("cd", d.Code), new SqlParam("ym", d.PeriodYm), new SqlParam("sc", std, NpgsqlDbType.Numeric), new SqlParam("ac", act, NpgsqlDbType.Numeric), new SqlParam("va", varAmt, NpgsqlDbType.Numeric), new SqlParam("dq", driver, NpgsqlDbType.Numeric), new SqlParam("sim", d.IsSimulation), new SqlParam("st", d.Status), new SqlParam("by", createdBy)));

    public async Task<IReadOnlyList<EmployeeDto>> ListEmployeesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,employee_code,person_id,full_name,position_code,manager_employee_id,contract_status,leave_balance_days,base_salary_vnd,row_version FROM hrm.employee WHERE tenant_id=@tenant AND company_id=@company ORDER BY employee_code LIMIT @lim",
            ReadEmp, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<EmployeeDto?> GetEmployeeAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,employee_code,person_id,full_name,position_code,manager_employee_id,contract_status,leave_balance_days,base_salary_vnd,row_version FROM hrm.employee WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadEmp, ct, C(new SqlParam("id", id)));
    public Task InsertEmployeeAsync(EmployeeDto d, decimal leaveBal, decimal salary, Guid createdBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO hrm.employee (tenant_id,company_id,id,employee_code,person_id,full_name,position_code,manager_employee_id,contract_status,leave_balance_days,base_salary_vnd,created_by) VALUES (@tenant,@company,@id,@ec,@pi,@fn,@pc,@mg,@cs,@lb,@bs,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ec", d.EmployeeCode), new SqlParam("pi", d.PersonId), new SqlParam("fn", d.FullName), new SqlParam("pc", d.PositionCode), SqlParam.Uuid("mg", d.ManagerEmployeeId), new SqlParam("cs", d.ContractStatus), new SqlParam("lb", leaveBal, NpgsqlDbType.Numeric), new SqlParam("bs", salary, NpgsqlDbType.Numeric), new SqlParam("by", createdBy)));
    public async Task UpdateEmployeeLeaveAsync(Guid id, decimal leaveBal, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE hrm.employee SET leave_balance_days=@lb,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("lb", leaveBal, NpgsqlDbType.Numeric))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<LeaveTimesheetDto?> GetLeaveTimesheetAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,record_kind,employee_id,period_ym,quantity,timezone,status,created_by,approved_by,row_version FROM hrm.leave_timesheet WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            r => new LeaveTimesheetDto(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetString(6), r.GetGuid(7), r.IsDBNull(8) ? null : r.GetGuid(8), r.GetInt64(9)), ct, C(new SqlParam("id", id)));
    public Task InsertLeaveTimesheetAsync(LeaveTimesheetDto d, decimal qty, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO hrm.leave_timesheet (tenant_id,company_id,id,record_kind,employee_id,period_ym,quantity,timezone,status,created_by) VALUES (@tenant,@company,@id,@rk,@ei,@ym,@qt,@tz,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("rk", d.RecordKind), new SqlParam("ei", d.EmployeeId), new SqlParam("ym", d.PeriodYm), new SqlParam("qt", qty, NpgsqlDbType.Numeric), new SqlParam("tz", d.Timezone), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateLeaveTimesheetAsync(LeaveTimesheetDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE hrm.leave_timesheet SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<PayrollRunDto>> ListPayrollRunsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,run_code,period_ym,gross_total,pit_total,insurance_employee_total,insurance_employer_total,net_pay_total,status,created_by,approved_by,row_version FROM payroll.payroll_run WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadRun, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<PayrollRunDto?> GetPayrollRunAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,run_code,period_ym,gross_total,pit_total,insurance_employee_total,insurance_employer_total,net_pay_total,status,created_by,approved_by,row_version FROM payroll.payroll_run WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadRun, ct, C(new SqlParam("id", id)));
    public Task InsertPayrollRunAsync(PayrollRunDto d, decimal gross, decimal pit, decimal insEmp, decimal insEr, decimal net, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payroll.payroll_run (tenant_id,company_id,id,run_code,period_ym,gross_total,pit_total,insurance_employee_total,insurance_employer_total,net_pay_total,status,created_by) VALUES (@tenant,@company,@id,@rc,@ym,@gt,@pt,@ie,@ir,@nt,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("rc", d.RunCode), new SqlParam("ym", d.PeriodYm), new SqlParam("gt", gross, NpgsqlDbType.Numeric), new SqlParam("pt", pit, NpgsqlDbType.Numeric), new SqlParam("ie", insEmp, NpgsqlDbType.Numeric), new SqlParam("ir", insEr, NpgsqlDbType.Numeric), new SqlParam("nt", net, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdatePayrollRunAsync(PayrollRunDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE payroll.payroll_run SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static BudgetEnvelopeDto ReadBudget(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetInt32(2), r.GetInt32(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetBoolean(7), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), r.GetString(11), r.GetGuid(12), r.IsDBNull(13) ? null : r.GetGuid(13), r.GetInt64(14));
    private static EmployeeDto ReadEmp(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), r.GetString(4), r.IsDBNull(5) ? null : r.GetGuid(5), r.GetString(6), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetInt64(9));
    private static PayrollRunDto ReadRun(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), DecimalText.Format(r.GetDecimal(3)), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetString(8), r.GetGuid(9), r.IsDBNull(10) ? null : r.GetGuid(10), r.GetInt64(11));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
}

public static class BudgetCostingHrmInfrastructureModule
{
    public static IServiceCollection AddBudgetCostingHrmModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, BudgetCostingHrmPermissionModule>();
        services.AddScoped<IBudgetCostingHrmStore, BudgetCostingHrmStore>();
        services.AddScoped<BudgetCostingHrmService>();
        return services;
    }
}
