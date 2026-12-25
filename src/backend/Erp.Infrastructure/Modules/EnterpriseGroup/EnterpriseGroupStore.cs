using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.EnterpriseGroup.Application;
using Erp.Core.Modules.EnterpriseGroup.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.EnterpriseGroup;

public sealed class EnterpriseGroupStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IEnterpriseGroupStore
{
    public async Task<IReadOnlyList<IcTransactionDto>> ListIcAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,ic_ref_no,tx_kind,counterparty_company_id,currency_code,due_to_amount,due_from_amount,status,created_by,approved_by,row_version FROM intercompany.ic_transaction WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadIc, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<IcTransactionDto?> GetIcAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,ic_ref_no,tx_kind,counterparty_company_id,currency_code,due_to_amount,due_from_amount,status,created_by,approved_by,row_version FROM intercompany.ic_transaction WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadIc, ct, C(new SqlParam("id", id)));
    public Task InsertIcAsync(IcTransactionDto d, decimal dt, decimal df, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO intercompany.ic_transaction (tenant_id,company_id,id,ic_ref_no,tx_kind,counterparty_company_id,currency_code,due_to_amount,due_from_amount,status,created_by) VALUES (@tenant,@company,@id,@rn,@tk,@cp,@cc,@dt,@df,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("rn", d.IcRefNo), new SqlParam("tk", d.TxKind), new SqlParam("cp", d.CounterpartyCompanyId), new SqlParam("cc", d.CurrencyCode), new SqlParam("dt", dt, NpgsqlDbType.Numeric), new SqlParam("df", df, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateIcAsync(IcTransactionDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE intercompany.ic_transaction SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ConPackageDto>> ListPackagesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,group_code,period_ym,entity_company_id,ownership_pct,local_currency,group_currency,cta_adjustment,ic_elimination_debit,ic_elimination_credit,nci_amount,status,created_by,approved_by,row_version FROM consolidation.con_package WHERE tenant_id=@tenant ORDER BY created_at DESC LIMIT @lim",
            ReadPkg, ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<ConPackageDto?> GetPackageAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,group_code,period_ym,entity_company_id,ownership_pct,local_currency,group_currency,cta_adjustment,ic_elimination_debit,ic_elimination_credit,nci_amount,status,created_by,approved_by,row_version FROM consolidation.con_package WHERE tenant_id=@tenant AND id=@id",
            ReadPkg, ct, T(new SqlParam("id", id)));
    public Task InsertPackageAsync(ConPackageDto d, decimal own, decimal cta, decimal dr, decimal cr, decimal nci, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO consolidation.con_package (tenant_id,id,group_code,period_ym,entity_company_id,ownership_pct,local_currency,group_currency,cta_adjustment,ic_elimination_debit,ic_elimination_credit,nci_amount,status,created_by) VALUES (@tenant,@id,@gc,@ym,@ec,@ow,@lc,@gr,@cta,@dr,@cr,@nci,@st,@by)",
            ct, T(new SqlParam("id", d.Id), new SqlParam("gc", d.GroupCode), new SqlParam("ym", d.PeriodYm), new SqlParam("ec", d.EntityCompanyId), new SqlParam("ow", own, NpgsqlDbType.Numeric), new SqlParam("lc", d.LocalCurrency), new SqlParam("gr", d.GroupCurrency), new SqlParam("cta", cta, NpgsqlDbType.Numeric), new SqlParam("dr", dr, NpgsqlDbType.Numeric), new SqlParam("cr", cr, NpgsqlDbType.Numeric), new SqlParam("nci", nci, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdatePackageAsync(ConPackageDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE consolidation.con_package SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND id=@id AND row_version=@ver",
            ct, T(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<EpmScenarioDto>> ListScenariosAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,scenario_code,plan_kind,fiscal_year,revenue_target,ebitda_target,capex_limit,status,created_by,approved_by,row_version FROM epm.plan_scenario WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadScen, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<EpmScenarioDto?> GetScenarioAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,scenario_code,plan_kind,fiscal_year,revenue_target,ebitda_target,capex_limit,status,created_by,approved_by,row_version FROM epm.plan_scenario WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadScen, ct, C(new SqlParam("id", id)));
    public Task InsertScenarioAsync(EpmScenarioDto d, decimal rev, decimal ebitda, decimal capex, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO epm.plan_scenario (tenant_id,company_id,id,scenario_code,plan_kind,fiscal_year,revenue_target,ebitda_target,capex_limit,status,created_by) VALUES (@tenant,@company,@id,@sc,@pk,@fy,@rv,@eb,@cx,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sc", d.ScenarioCode), new SqlParam("pk", d.PlanKind), new SqlParam("fy", d.FiscalYear), new SqlParam("rv", rev, NpgsqlDbType.Numeric), new SqlParam("eb", ebitda, NpgsqlDbType.Numeric), new SqlParam("cx", capex, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateScenarioAsync(EpmScenarioDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE epm.plan_scenario SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<GrcRiskControlDto>> ListRiskControlsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,record_kind,code,title,severity,legal_hold_active,status,owner_user_id,verified_by,row_version FROM grc_ent.risk_control WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadGrc, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<GrcRiskControlDto?> GetRiskControlAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,record_kind,code,title,severity,legal_hold_active,status,owner_user_id,verified_by,row_version FROM grc_ent.risk_control WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadGrc, ct, C(new SqlParam("id", id)));
    public Task InsertRiskControlAsync(GrcRiskControlDto d, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO grc_ent.risk_control (tenant_id,company_id,id,record_kind,code,title,severity,legal_hold_active,status,owner_user_id) VALUES (@tenant,@company,@id,@rk,@cd,@ti,@sv,@lh,@st,@ow)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("rk", d.RecordKind), new SqlParam("cd", d.Code), new SqlParam("ti", d.Title), new SqlParam("sv", d.Severity), new SqlParam("lh", d.LegalHoldActive), new SqlParam("st", d.Status), new SqlParam("ow", d.OwnerUserId)));
    public async Task UpdateRiskControlAsync(GrcRiskControlDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE grc_ent.risk_control SET status=@st,verified_by=@vb,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("vb", d.VerifiedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static IcTransactionDto ReadIc(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetGuid(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetGuid(8), r.IsDBNull(9) ? null : r.GetGuid(9), r.GetInt64(10));
    private static ConPackageDto ReadPkg(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetGuid(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetString(6), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), r.GetString(11), r.GetGuid(12), r.IsDBNull(13) ? null : r.GetGuid(13), r.GetInt64(14));
    private static EpmScenarioDto ReadScen(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt32(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetGuid(8), r.IsDBNull(9) ? null : r.GetGuid(9), r.GetInt64(10));
    private static GrcRiskControlDto ReadGrc(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetBoolean(5), r.GetString(6), r.GetGuid(7), r.IsDBNull(8) ? null : r.GetGuid(8), r.GetInt64(9));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
    private SqlParam[] T(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), .. extra];
}

public static class EnterpriseGroupInfrastructureModule
{
    public static IServiceCollection AddEnterpriseGroupModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, EnterpriseGroupPermissionModule>();
        services.AddScoped<IEnterpriseGroupStore, EnterpriseGroupStore>();
        services.AddScoped<EnterpriseGroupService>();
        return services;
    }
}
