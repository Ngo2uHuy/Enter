using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Assets.Application;
using Erp.Core.Modules.Assets.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Assets;

public sealed partial class AssetStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IAssetStore
{
    private const string PolSel = "SELECT id, code, name, method, useful_life_months, residual_rate, effective_from, status, created_by, approved_by, row_version FROM assets.depreciation_policy WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<DepreciationPolicyDto>> ListPoliciesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(PolSel + "ORDER BY code LIMIT @lim", ReadPol, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<DepreciationPolicyDto?> GetPolicyAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(PolSel + "AND id = @id", ReadPol, ct, C(new SqlParam("id", id)));
    public Task InsertPolicyAsync(DepreciationPolicyDto p, decimal residualRate, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO assets.depreciation_policy (tenant_id, company_id, id, code, name, method, useful_life_months, residual_rate, effective_from, status, created_by) VALUES (@tenant, @company, @id, @c, @n, @m, @l, @rr, @ef, 'draft', @by)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("c", p.Code), new SqlParam("n", p.Name), new SqlParam("m", p.Method), new SqlParam("l", (long)p.UsefulLifeMonths), new SqlParam("rr", residualRate), new SqlParam("ef", p.EffectiveFrom, NpgsqlDbType.Date), new SqlParam("by", p.CreatedBy)));
    public async Task ActivatePolicyAsync(DepreciationPolicyDto p, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE assets.depreciation_policy SET status = 'active', approved_by = @by, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static DepreciationPolicyDto ReadPol(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), (int)r.GetInt64(4), DecimalText.Format(r.GetDecimal(5)), r.GetFieldValue<DateOnly>(6), r.GetString(7), r.GetGuid(8), r.GetNullableGuid(9), r.GetInt64(10));
}

public static class AssetsInfrastructureModule
{
    public static IServiceCollection AddAssetsModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, AssetPermissionModule>();
        services.AddScoped<IAssetStore, AssetStore>();
        services.AddScoped<AssetLifecycleService>();
        services.AddScoped<AssetDepreciationAndDisposalService>();
        services.AddScoped<PrepaidToolService>();
        return services;
    }
}