using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.GlobalTier.Application;
using Erp.Core.Modules.GlobalTier.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.GlobalTier;

public sealed class GlobalTierStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IGlobalTierStore
{
    public async Task<IReadOnlyList<DataResidencyPolicyDto>> ListResidencyAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,policy_code,allowed_regions,release_ring,privileged_ticket_required,status,row_version FROM global_tier.data_residency_policy WHERE tenant_id=@tenant ORDER BY updated_at DESC LIMIT @lim",
            ReadRes, ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<DataResidencyPolicyDto?> GetActiveResidencyAsync(CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,policy_code,allowed_regions,release_ring,privileged_ticket_required,status,row_version FROM global_tier.data_residency_policy WHERE tenant_id=@tenant AND status='active' ORDER BY updated_at DESC LIMIT 1",
            ReadRes, ct, T());
    public Task InsertResidencyAsync(DataResidencyPolicyDto d, Guid by, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO global_tier.data_residency_policy (tenant_id,id,policy_code,allowed_regions,release_ring,privileged_ticket_required,status,updated_by) VALUES (@tenant,@id,@pc,@ar,@rr,@pt,@st,@by)",
            ct, T(new SqlParam("id", d.Id), new SqlParam("pc", d.PolicyCode), new SqlParam("ar", d.AllowedRegions), new SqlParam("rr", d.ReleaseRing), new SqlParam("pt", d.PrivilegedTicketRequired), new SqlParam("st", d.Status), new SqlParam("by", by)));

    public async Task<IReadOnlyList<GroupRestatementPackDto>> ListRestatementsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,pack_code,period_ym,restatement_no,as_published_hash,restatement_reason,equity_adjustment,status,created_by,approved_by,row_version FROM global_tier.group_restatement_pack WHERE tenant_id=@tenant ORDER BY created_at DESC LIMIT @lim",
            ReadRest, ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<GroupRestatementPackDto?> GetRestatementAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,pack_code,period_ym,restatement_no,as_published_hash,restatement_reason,equity_adjustment,status,created_by,approved_by,row_version FROM global_tier.group_restatement_pack WHERE tenant_id=@tenant AND id=@id",
            ReadRest, ct, T(new SqlParam("id", id)));
    public Task InsertRestatementAsync(GroupRestatementPackDto d, decimal eqAdj, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO global_tier.group_restatement_pack (tenant_id,id,pack_code,period_ym,restatement_no,as_published_hash,restatement_reason,equity_adjustment,status,created_by) VALUES (@tenant,@id,@pc,@ym,@rn,@ah,@rr,@eq,@st,@by)",
            ct, T(new SqlParam("id", d.Id), new SqlParam("pc", d.PackCode), new SqlParam("ym", d.PeriodYm), new SqlParam("rn", d.RestatementNo), new SqlParam("ah", d.AsPublishedHash), SqlParam.Text("rr", d.RestatementReason), new SqlParam("eq", eqAdj, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateRestatementAsync(GroupRestatementPackDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE global_tier.group_restatement_pack SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND id=@id AND row_version=@ver",
            ct, T(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<AiGovernancePolicyDto>> ListAiPoliciesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,provider_region,consent_required,external_transfer_allowed,monthly_budget_vnd,kill_switch_enabled,assessment_kind,row_version FROM global_tier.ai_governance_policy WHERE tenant_id=@tenant ORDER BY updated_at DESC LIMIT @lim",
            r => new AiGovernancePolicyDto(r.GetGuid(0), r.GetString(1), r.GetBoolean(2), r.GetBoolean(3), DecimalText.Format(r.GetDecimal(4)), r.GetBoolean(5), r.GetString(6), r.GetInt64(7)), ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertAiPolicyAsync(AiGovernancePolicyDto d, decimal budget, Guid by, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO global_tier.ai_governance_policy (tenant_id,id,provider_region,consent_required,external_transfer_allowed,monthly_budget_vnd,kill_switch_enabled,assessment_kind,updated_by) VALUES (@tenant,@id,@pr,@cr,@et,@mb,@ks,@ak,@by)",
            ct, T(new SqlParam("id", d.Id), new SqlParam("pr", d.ProviderRegion), new SqlParam("cr", d.ConsentRequired), new SqlParam("et", d.ExternalTransferAllowed), new SqlParam("mb", budget, NpgsqlDbType.Numeric), new SqlParam("ks", d.KillSwitchEnabled), new SqlParam("ak", d.AssessmentKind), new SqlParam("by", by)));

    public async Task<IReadOnlyList<CrossCellEventDto>> ListCrossCellEventsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,capability_id,correlation_key,sequence_no,manifest_hash,target_region,status,row_version FROM global_tier.cross_cell_event WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            r => new CrossCellEventDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt64(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetInt64(7)), ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertCrossCellEventAsync(CrossCellEventDto d, Guid by, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO global_tier.cross_cell_event (tenant_id,company_id,id,capability_id,correlation_key,sequence_no,manifest_hash,target_region,status,created_by) VALUES (@tenant,@company,@id,@ci,@ck,@sq,@mh,@tr,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ci", d.CapabilityId), new SqlParam("ck", d.CorrelationKey), new SqlParam("sq", d.SequenceNo), new SqlParam("mh", d.ManifestHash), new SqlParam("tr", d.TargetRegion), new SqlParam("st", d.Status), new SqlParam("by", by)));

    private static DataResidencyPolicyDto ReadRes(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetBoolean(4), r.GetString(5), r.GetInt64(6));
    private static GroupRestatementPackDto ReadRest(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt32(3), r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetGuid(8), r.IsDBNull(9) ? null : r.GetGuid(9), r.GetInt64(10));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
    private SqlParam[] T(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), .. extra];
}

public static class GlobalTierInfrastructureModule
{
    public static IServiceCollection AddGlobalTierModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, GlobalTierPermissionModule>();
        services.AddScoped<IGlobalTierStore, GlobalTierStore>();
        services.AddScoped<GlobalTierService>();
        return services;
    }
}
