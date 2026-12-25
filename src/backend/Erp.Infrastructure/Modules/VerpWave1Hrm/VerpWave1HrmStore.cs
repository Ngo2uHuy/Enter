using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.VerpWave1Hrm.Application;
using Erp.Core.Modules.VerpWave1Hrm.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.VerpWave1Hrm;

public sealed class VerpWave1HrmStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IVerpWave1HrmStore
{
    public async Task<IReadOnlyList<LeaveQuotaRuleDto>> ListQuotaRulesAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,rule_code,rule_name,base_annual_days,seniority_step_years,seniority_bonus_days,max_carryover_days,is_active,row_version FROM hrm.leave_quota_rule WHERE tenant_id=@tenant AND company_id=@company ORDER BY rule_code",
            r => new LeaveQuotaRuleDto(r.GetGuid(0), r.GetString(1), r.GetString(2), DecimalText.Format(r.GetDecimal(3)), r.GetInt32(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetBoolean(7), r.GetInt64(8)), ct, C()).ConfigureAwait(false);

    public Task InsertQuotaRuleAsync(LeaveQuotaRuleDto d, decimal b, decimal sb, decimal mc, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO hrm.leave_quota_rule (tenant_id,company_id,id,rule_code,rule_name,base_annual_days,seniority_step_years,seniority_bonus_days,max_carryover_days,is_active,created_by) VALUES (@tenant,@company,@id,@rc,@rn,@b,@st,@sb,@mc,true,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("rc", d.RuleCode), new SqlParam("rn", d.RuleName), new SqlParam("b", b, NpgsqlDbType.Numeric), new SqlParam("st", d.SeniorityStepYears), new SqlParam("sb", sb, NpgsqlDbType.Numeric), new SqlParam("mc", mc, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<LeaveBalanceEntryDto>> ListBalanceLedgerAsync(string? employeeCode, CancellationToken ct)
        => await db.QueryAsync("SELECT id,employee_code,leave_year,entry_kind,delta_days,balance_after,reference_no,note,created_at FROM hrm.leave_balance_ledger WHERE tenant_id=@tenant AND company_id=@company AND (@emp IS NULL OR employee_code=@emp) ORDER BY created_at DESC LIMIT 200",
            r => new LeaveBalanceEntryDto(r.GetGuid(0), r.GetString(1), r.GetInt32(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.IsDBNull(6) ? null : r.GetString(6), r.IsDBNull(7) ? null : r.GetString(7), r.GetFieldValue<DateTimeOffset>(8)), ct, C(new SqlParam("emp", employeeCode, NpgsqlDbType.Text))).ConfigureAwait(false);

    public async Task<decimal> GetCurrentLeaveBalanceAsync(string employeeCode, int leaveYear, CancellationToken ct)
    {
        var list = await db.QueryAsync("SELECT balance_after FROM hrm.leave_balance_ledger WHERE tenant_id=@tenant AND company_id=@company AND employee_code=@emp AND leave_year=@yr ORDER BY created_at DESC, id DESC LIMIT 1",
            r => r.GetDecimal(0), ct, C(new SqlParam("emp", employeeCode), new SqlParam("yr", leaveYear))).ConfigureAwait(false);
        if (list.Count > 0) return list[0];
        var emp = await db.QueryAsync("SELECT leave_balance_days FROM hrm.employee WHERE tenant_id=@tenant AND company_id=@company AND employee_code=@emp LIMIT 1",
            r => r.GetDecimal(0), ct, C(new SqlParam("emp", employeeCode))).ConfigureAwait(false);
        return emp.Count > 0 ? emp[0] : 12m;
    }

    public async Task InsertBalanceEntryAsync(LeaveBalanceEntryDto d, decimal delta, decimal balAfter, Guid actor, CancellationToken ct)
    {
        await db.ExecuteAsync("INSERT INTO hrm.leave_balance_ledger (tenant_id,company_id,id,employee_code,leave_year,entry_kind,delta_days,balance_after,reference_no,note,created_by) VALUES (@tenant,@company,@id,@emp,@yr,@ek,@dl,@ba,@rf,@nt,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("emp", d.EmployeeCode), new SqlParam("yr", d.LeaveYear), new SqlParam("ek", d.EntryKind), new SqlParam("dl", delta, NpgsqlDbType.Numeric), new SqlParam("ba", balAfter, NpgsqlDbType.Numeric), new SqlParam("rf", d.ReferenceNo, NpgsqlDbType.Text), new SqlParam("nt", d.Note, NpgsqlDbType.Text), new SqlParam("by", actor))).ConfigureAwait(false);
        await db.ExecuteAsync("UPDATE hrm.employee SET leave_balance_days=@ba,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND employee_code=@emp",
            ct, C(new SqlParam("ba", balAfter, NpgsqlDbType.Numeric), new SqlParam("emp", d.EmployeeCode))).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<LeaveRequestDto>> ListLeaveRequestsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,request_no,employee_code,leave_type,from_date,to_date,session_mode,leave_days,handover_to,reason,status,created_by,approved_by,row_version FROM hrm.leave_request WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200", ReadLeave, ct, C()).ConfigureAwait(false);

    public Task<LeaveRequestDto?> GetLeaveRequestAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,request_no,employee_code,leave_type,from_date,to_date,session_mode,leave_days,handover_to,reason,status,created_by,approved_by,row_version FROM hrm.leave_request WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadLeave, ct, C(new SqlParam("id", id)));

    public async Task<bool> HasOverlappingLeaveAsync(string employeeCode, DateOnly fromDate, DateOnly toDate, CancellationToken ct)
    {
        var list = await db.QueryAsync("SELECT 1 FROM hrm.leave_request WHERE tenant_id=@tenant AND company_id=@company AND employee_code=@emp AND status IN ('submitted','approved') AND from_date<=@td AND to_date>=@fd LIMIT 1",
            r => r.GetInt32(0), ct, C(new SqlParam("emp", employeeCode), new SqlParam("fd", fromDate, NpgsqlDbType.Date), new SqlParam("td", toDate, NpgsqlDbType.Date))).ConfigureAwait(false);
        return list.Count > 0;
    }

    public Task InsertLeaveRequestAsync(LeaveRequestDto d, decimal days, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO hrm.leave_request (tenant_id,company_id,id,request_no,employee_code,leave_type,from_date,to_date,session_mode,leave_days,handover_to,reason,status,created_by) VALUES (@tenant,@company,@id,@no,@emp,@lt,@fd,@td,@sm,@days,@ho,@rs,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.RequestNo), new SqlParam("emp", d.EmployeeCode), new SqlParam("lt", d.LeaveType), new SqlParam("fd", d.FromDate, NpgsqlDbType.Date), new SqlParam("td", d.ToDate, NpgsqlDbType.Date), new SqlParam("sm", d.SessionMode), new SqlParam("days", days, NpgsqlDbType.Numeric), new SqlParam("ho", d.HandoverTo, NpgsqlDbType.Text), new SqlParam("rs", d.Reason), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));

    public async Task UpdateLeaveRequestAsync(Guid id, string status, Guid? approvedBy, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE hrm.leave_request SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status), SqlParam.Uuid("ab", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<OvertimeRequestDto>> ListOvertimeRequestsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,request_no,employee_code,work_date,ot_hours,rate_multiplier,weighted_hours,reason,status,created_by,approved_by,row_version FROM hrm.overtime_request WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200", ReadOt, ct, C()).ConfigureAwait(false);

    public Task<OvertimeRequestDto?> GetOvertimeRequestAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,request_no,employee_code,work_date,ot_hours,rate_multiplier,weighted_hours,reason,status,created_by,approved_by,row_version FROM hrm.overtime_request WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadOt, ct, C(new SqlParam("id", id)));

    public Task InsertOvertimeRequestAsync(OvertimeRequestDto d, decimal h, decimal rate, decimal w, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO hrm.overtime_request (tenant_id,company_id,id,request_no,employee_code,work_date,ot_hours,rate_multiplier,weighted_hours,reason,status,created_by) VALUES (@tenant,@company,@id,@no,@emp,@wd,@h,@rt,@w,@rs,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.RequestNo), new SqlParam("emp", d.EmployeeCode), new SqlParam("wd", d.WorkDate, NpgsqlDbType.Date), new SqlParam("h", h, NpgsqlDbType.Numeric), new SqlParam("rt", rate, NpgsqlDbType.Numeric), new SqlParam("w", w, NpgsqlDbType.Numeric), new SqlParam("rs", d.Reason), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));

    public async Task UpdateOvertimeRequestAsync(Guid id, string status, Guid approvedBy, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE hrm.overtime_request SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status), new SqlParam("ab", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ShiftConfigDto>> ListShiftConfigsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,shift_code,shift_name,start_time,end_time,break_minutes,late_grace_minutes,is_active,row_version FROM hrm.shift_config WHERE tenant_id=@tenant AND company_id=@company ORDER BY shift_code",
            r => new ShiftConfigDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5), r.GetInt32(6), r.GetBoolean(7), r.GetInt64(8)), ct, C()).ConfigureAwait(false);

    public Task InsertShiftConfigAsync(ShiftConfigDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO hrm.shift_config (tenant_id,company_id,id,shift_code,shift_name,start_time,end_time,break_minutes,late_grace_minutes,is_active,created_by) VALUES (@tenant,@company,@id,@sc,@sn,@st,@et,@bm,@lg,true,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sc", d.ShiftCode), new SqlParam("sn", d.ShiftName), new SqlParam("st", d.StartTime), new SqlParam("et", d.EndTime), new SqlParam("bm", d.BreakMinutes), new SqlParam("lg", d.LateGraceMinutes), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<DailyTimesheetDto>> ListDailyTimesheetsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,employee_code,work_date,shift_code,check_in,check_out,work_units,missing_punch,absence_code,row_version FROM hrm.daily_timesheet WHERE tenant_id=@tenant AND company_id=@company ORDER BY work_date DESC LIMIT 200",
            r => new DailyTimesheetDto(r.GetGuid(0), r.GetString(1), DateOnly.FromDateTime(r.GetDateTime(2)), r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), DecimalText.Format(r.GetDecimal(6)), r.GetBoolean(7), r.IsDBNull(8) ? null : r.GetString(8), r.GetInt64(9)), ct, C()).ConfigureAwait(false);

    public Task InsertDailyTimesheetAsync(DailyTimesheetDto d, decimal units, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO hrm.daily_timesheet (tenant_id,company_id,id,employee_code,work_date,shift_code,check_in,check_out,work_units,missing_punch,absence_code,created_by) VALUES (@tenant,@company,@id,@emp,@wd,@sc,@ci,@co,@wu,@mp,@ab,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("emp", d.EmployeeCode), new SqlParam("wd", d.WorkDate, NpgsqlDbType.Date), new SqlParam("sc", d.ShiftCode), new SqlParam("ci", d.CheckIn, NpgsqlDbType.Text), new SqlParam("co", d.CheckOut, NpgsqlDbType.Text), new SqlParam("wu", units, NpgsqlDbType.Numeric), new SqlParam("mp", d.MissingPunch), new SqlParam("ab", d.AbsenceCode, NpgsqlDbType.Text), new SqlParam("by", actor)));

    public async Task<int> AggregateDailyTimesheetsToMonthlyAsync(string periodYm, string employeeCode, Guid actor, CancellationToken ct)
    {
        var rows = await db.QueryAsync(
            "SELECT work_units, missing_punch, absence_code FROM hrm.daily_timesheet WHERE tenant_id=@tenant AND company_id=@company AND employee_code=@emp AND to_char(work_date,'YYYY-MM')=@ym",
            r => (r.GetDecimal(0), r.GetBoolean(1), r.IsDBNull(2) ? null : r.GetString(2)),
            ct, C(new SqlParam("emp", employeeCode), new SqlParam("ym", periodYm))).ConfigureAwait(false);
        if (rows.Count == 0) return 0;
        var actDays = rows.Where(x => x.Item3 is null).Sum(x => x.Item1);
        var paidLeave = rows.Count(x => x.Item3 == "P");
        var unpaidLeave = rows.Count(x => x.Item3 == "Ro");
        var sickLeave = rows.Count(x => x.Item3 == "Om");
        var missing = rows.Count(x => x.Item2);
        await db.ExecuteAsync(
            """
            INSERT INTO hrm.attendance_summary (tenant_id,company_id,id,employee_code,period_ym,standard_work_days,actual_work_days,overtime_hours,paid_leave_days,unpaid_leave_days,sick_leave_days,missing_punch_count,status,created_by)
            VALUES (@tenant,@company,@id,@emp,@ym,26,@act,0,@pl,@ul,@sl,@mp,'draft',@by)
            ON CONFLICT (tenant_id,company_id,employee_code,period_ym)
            DO UPDATE SET actual_work_days=EXCLUDED.actual_work_days,paid_leave_days=EXCLUDED.paid_leave_days,unpaid_leave_days=EXCLUDED.unpaid_leave_days,sick_leave_days=EXCLUDED.sick_leave_days,missing_punch_count=EXCLUDED.missing_punch_count,row_version=hrm.attendance_summary.row_version+1
            """,
            ct, C(new SqlParam("id", Guid.CreateVersion7()), new SqlParam("emp", employeeCode), new SqlParam("ym", periodYm), new SqlParam("act", actDays, NpgsqlDbType.Numeric), new SqlParam("pl", (decimal)paidLeave, NpgsqlDbType.Numeric), new SqlParam("ul", (decimal)unpaidLeave, NpgsqlDbType.Numeric), new SqlParam("sl", (decimal)sickLeave, NpgsqlDbType.Numeric), new SqlParam("mp", missing), new SqlParam("by", actor))).ConfigureAwait(false);
        return rows.Count;
    }

    public async Task<IReadOnlyList<PayrollAdditionBillDto>> ListPayrollAdditionsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,bill_no,period_ym,employee_code,bill_kind,amount_vnd,note,status,created_by,approved_by,row_version FROM payroll.period_addition_bill WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200", ReadAdd, ct, C()).ConfigureAwait(false);

    public Task<PayrollAdditionBillDto?> GetPayrollAdditionAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,bill_no,period_ym,employee_code,bill_kind,amount_vnd,note,status,created_by,approved_by,row_version FROM payroll.period_addition_bill WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadAdd, ct, C(new SqlParam("id", id)));

    public Task InsertPayrollAdditionAsync(PayrollAdditionBillDto d, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payroll.period_addition_bill (tenant_id,company_id,id,bill_no,period_ym,employee_code,bill_kind,amount_vnd,note,status,created_by) VALUES (@tenant,@company,@id,@no,@ym,@emp,@bk,@amt,@nt,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.BillNo), new SqlParam("ym", d.PeriodYm), new SqlParam("emp", d.EmployeeCode), new SqlParam("bk", d.BillKind), new SqlParam("amt", amt, NpgsqlDbType.Numeric), new SqlParam("nt", d.Note, NpgsqlDbType.Text), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));

    public async Task UpdatePayrollAdditionAsync(Guid id, string status, Guid approvedBy, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE payroll.period_addition_bill SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status), new SqlParam("ab", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static LeaveRequestDto ReadLeave(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DateOnly.FromDateTime(r.GetDateTime(4)), DateOnly.FromDateTime(r.GetDateTime(5)), r.GetString(6), DecimalText.Format(r.GetDecimal(7)), r.IsDBNull(8) ? null : r.GetString(8), r.GetString(9), r.GetString(10), r.GetGuid(11), r.IsDBNull(12) ? null : r.GetGuid(12), r.GetInt64(13));
    private static OvertimeRequestDto ReadOt(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), DateOnly.FromDateTime(r.GetDateTime(3)), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetString(8), r.GetGuid(9), r.IsDBNull(10) ? null : r.GetGuid(10), r.GetInt64(11));
    private static PayrollAdditionBillDto ReadAdd(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), r.IsDBNull(6) ? null : r.GetString(6), r.GetString(7), r.GetGuid(8), r.IsDBNull(9) ? null : r.GetGuid(9), r.GetInt64(10));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
}

public static class VerpWave1HrmInfrastructureModule
{
    public static IServiceCollection AddVerpWave1HrmSuite(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, VerpWave1HrmPermissionModule>();
        services.AddScoped<IVerpWave1HrmStore, VerpWave1HrmStore>();
        services.AddScoped<VerpWave1HrmService>();
        services.AddScoped<Erp.Core.Modules.McpIntegration.Contracts.IMcpToolProvider, VerpWave1HrmMcpToolProvider>();
        return services;
    }
}
