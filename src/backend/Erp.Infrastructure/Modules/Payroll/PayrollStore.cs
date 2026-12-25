using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Payroll.Application;
using Erp.Core.Modules.Payroll.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Payroll;

public sealed class PayrollStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IPayrollStore
{
    private const string PolSel = "SELECT id,regime_code,effective_from,effective_to,base_salary_cap,region_min_wage_cap,bhxh_emp_rate,bhxh_er_rate,bhyt_emp_rate,bhyt_er_rate,bhtn_emp_rate,bhtn_er_rate,kpcd_rate,rule_version,status,created_by,approved_by,row_version FROM payroll.insurance_policy_param WHERE tenant_id=@tenant AND company_id=@company ";
    private const string DecSel = "SELECT id,period_ym,declaration_type,employee_external_ref,masked_national_id,salary_basis,bhxh_amount,bhyt_amount,bhtn_amount,kpcd_amount,currency_code,policy_revision,source_batch_hash,status,created_by,approved_by,exported_by,journal_id,row_version FROM payroll.insurance_declaration WHERE tenant_id=@tenant AND company_id=@company ";

    public async Task<IReadOnlyList<InsurancePolicyParamDto>> ListPoliciesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(PolSel + "ORDER BY effective_from DESC LIMIT @lim", ReadPol, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<InsurancePolicyParamDto?> GetPolicyAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(PolSel + "AND id=@id", ReadPol, ct, C(new SqlParam("id", id)));
    public Task InsertPolicyAsync(InsurancePolicyParamDto p, decimal baseCap, decimal regionCap, decimal bhxhEmp, decimal bhxhEr, decimal bhytEmp, decimal bhytEr, decimal bhtnEmp, decimal bhtnEr, decimal kpcd, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payroll.insurance_policy_param (tenant_id,company_id,id,regime_code,effective_from,effective_to,base_salary_cap,region_min_wage_cap,bhxh_emp_rate,bhxh_er_rate,bhyt_emp_rate,bhyt_er_rate,bhtn_emp_rate,bhtn_er_rate,kpcd_rate,rule_version,status,created_by) VALUES (@tenant,@company,@id,@reg,@ef,@et,@bc,@rc,@be,@br,@ye,@yr,@te,@tr,@kp,@rv,'draft',@by)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("reg", p.RegimeCode), new SqlParam("ef", p.EffectiveFrom, NpgsqlDbType.Date), p.EffectiveTo is { } et ? new SqlParam("et", et, NpgsqlDbType.Date) : new SqlParam("et", DBNull.Value, NpgsqlDbType.Date),
                new SqlParam("bc", baseCap), new SqlParam("rc", regionCap), new SqlParam("be", bhxhEmp), new SqlParam("br", bhxhEr), new SqlParam("ye", bhytEmp), new SqlParam("yr", bhytEr), new SqlParam("te", bhtnEmp), new SqlParam("tr", bhtnEr), new SqlParam("kp", kpcd), new SqlParam("rv", p.RuleVersion), new SqlParam("by", p.CreatedBy)));
    public async Task UpdatePolicyAsync(InsurancePolicyParamDto p, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE payroll.insurance_policy_param SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("st", p.Status), SqlParam.Uuid("ab", p.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<InsuranceDeclarationDto>> ListDeclarationsAsync(string? periodYm, int limit, CancellationToken ct)
        => await db.QueryAsync(DecSel + "AND (@ym::text IS NULL OR period_ym=@ym) ORDER BY created_at DESC LIMIT @lim", ReadDec, ct, C(SqlParam.Text("ym", periodYm), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<InsuranceDeclarationDto?> GetDeclarationAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(DecSel + "AND id=@id", ReadDec, ct, C(new SqlParam("id", id)));
    public Task InsertDeclarationAsync(InsuranceDeclarationDto d, decimal salary, decimal bhxh, decimal bhyt, decimal bhtn, decimal kpcd, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payroll.insurance_declaration (tenant_id,company_id,id,period_ym,declaration_type,employee_external_ref,masked_national_id,salary_basis,bhxh_amount,bhyt_amount,bhtn_amount,kpcd_amount,currency_code,policy_revision,source_batch_hash,status,created_by) VALUES (@tenant,@company,@id,@ym,@dt,@er,@nid,@sal,@bx,@bya,@bt,@kp,@cur,@pr,@hash,'draft',@cb)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ym", d.PeriodYm), new SqlParam("dt", d.DeclarationType), new SqlParam("er", d.EmployeeExternalRef), new SqlParam("nid", d.MaskedNationalId), new SqlParam("sal", salary), new SqlParam("bx", bhxh), new SqlParam("bya", bhyt), new SqlParam("bt", bhtn), new SqlParam("kp", kpcd), new SqlParam("cur", d.CurrencyCode), new SqlParam("pr", d.PolicyRevision), new SqlParam("hash", d.SourceBatchHash), new SqlParam("cb", d.CreatedBy)));
    public async Task UpdateDeclarationAsync(InsuranceDeclarationDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE payroll.insurance_declaration SET status=@st,approved_by=COALESCE(@ab,approved_by),exported_by=COALESCE(@eb,exported_by),journal_id=COALESCE(@jid,journal_id),row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy), SqlParam.Uuid("eb", d.ExportedBy), SqlParam.Uuid("jid", d.JournalId))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static InsurancePolicyParamDto ReadPol(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetFieldValue<DateOnly>(2), r.IsDBNull(3) ? null : r.GetFieldValue<DateOnly>(3),
        DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)),
        DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), DecimalText.Format(r.GetDecimal(11)),
        DecimalText.Format(r.GetDecimal(12)), r.GetString(13), r.GetString(14), r.GetGuid(15), r.GetNullableGuid(16), r.GetInt64(17));
    private static InsuranceDeclarationDto ReadDec(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
        DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)),
        DecimalText.Format(r.GetDecimal(9)), r.GetString(10), r.GetString(11), r.GetString(12), r.GetString(13), r.GetGuid(14), r.GetNullableGuid(15), r.GetNullableGuid(16), r.GetNullableGuid(17), r.GetInt64(18));
}

public static class PayrollInfrastructureModule
{
    public static IServiceCollection AddPayrollModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, PayrollPermissionModule>();
        services.AddScoped<IPayrollStore, PayrollStore>();
        services.AddScoped<PayrollInsuranceService>();
        return services;
    }
}
