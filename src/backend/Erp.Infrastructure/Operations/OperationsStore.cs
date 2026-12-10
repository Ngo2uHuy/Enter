using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Operations;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Operations;

public sealed partial class OperationsStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IOperationsStore
{
    public async Task<IReadOnlyList<PrivacyConsentDto>> ListConsentsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, subject_ref, purpose_code, consent_version, granted, proof_hash, recorded_at, withdrawn_at, row_version FROM governance.privacy_consent WHERE tenant_id = @tenant ORDER BY recorded_at DESC LIMIT @lim",
            r => new PrivacyConsentDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetBoolean(4), r.GetString(5), r.GetFieldValue<DateTimeOffset>(6), r.IsDBNull(7) ? null : r.GetFieldValue<DateTimeOffset>(7), r.GetInt64(8)), ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertConsentAsync(PrivacyConsentDto c, Guid recordedBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO governance.privacy_consent (tenant_id, id, subject_ref, purpose_code, consent_version, granted, proof_hash, recorded_by, recorded_at, withdrawn_at) VALUES (@tenant, @id, @sr, @pu, @pv, @g, @ph, @by, @at, @wa)",
            ct, T(new SqlParam("id", c.Id), new SqlParam("sr", c.SubjectRef), new SqlParam("pu", c.PurposeCode), new SqlParam("pv", c.ConsentVersion), new SqlParam("g", c.Granted), new SqlParam("ph", c.ProofHash), new SqlParam("by", recordedBy), new SqlParam("at", c.RecordedAt, NpgsqlDbType.TimestampTz), new SqlParam("wa", c.WithdrawnAt, NpgsqlDbType.TimestampTz)));

    private const string DsrSel = "SELECT id, request_no, subject_ref, request_kind, preserves_statutory_finance, sla_due_at, status, resolution_note, created_by, approved_by, row_version FROM governance.privacy_dsr WHERE tenant_id = @tenant ";
    public async Task<IReadOnlyList<PrivacyDsrDto>> ListDsrsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(DsrSel + "ORDER BY created_at DESC LIMIT @lim", ReadDsr, ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<PrivacyDsrDto?> GetDsrAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(DsrSel + "AND id = @id", ReadDsr, ct, T(new SqlParam("id", id)));
    public Task InsertDsrAsync(PrivacyDsrDto d, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO governance.privacy_dsr (tenant_id, id, request_no, subject_ref, request_kind, preserves_statutory_finance, sla_due_at, status, created_by) VALUES (@tenant, @id, @no, @sr, @rk, @pf, @sla, @s, @by)",
            ct, T(new SqlParam("id", d.Id), new SqlParam("no", d.RequestNo), new SqlParam("sr", d.SubjectRef), new SqlParam("rk", d.RequestKind), new SqlParam("pf", d.PreservesStatutoryFinance), new SqlParam("sla", d.SlaDueAt, NpgsqlDbType.TimestampTz), new SqlParam("s", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateDsrAsync(PrivacyDsrDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE governance.privacy_dsr SET status = @s, resolution_note = @rn, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND id = @id AND row_version = @ver",
            ct, T(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("s", d.Status), new SqlParam("rn", d.ResolutionNote), new SqlParam("ab", d.ApprovedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] T(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static PrivacyDsrDto ReadDsr(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetBoolean(4), r.GetFieldValue<DateTimeOffset>(5), r.GetString(6), r.GetNullableString(7), r.GetGuid(8), r.GetNullableGuid(9), r.GetInt64(10));
}

public static class OperationsInfrastructureModule
{
    public static IServiceCollection AddOperationsModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, OperationsPermissionModule>();
        services.AddScoped<IOperationsStore, OperationsStore>();
        services.AddScoped<PrivacyGovernanceService>();
        services.AddScoped<DataImportAndOutboxService>();
        services.AddScoped<PlatformBackupAndQuotaService>();
        services.AddScoped<PlatformResilienceAndSecurityService>();
        services.AddScoped<WorkspaceAndOnboardingService>();
        return services;
    }
}
