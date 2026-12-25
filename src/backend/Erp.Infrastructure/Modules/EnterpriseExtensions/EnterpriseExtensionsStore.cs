using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.EnterpriseExtensions.Application;
using Erp.Core.Modules.EnterpriseExtensions.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.EnterpriseExtensions;

public sealed class EnterpriseExtensionsStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IEnterpriseExtensionsStore
{
    public async Task<IReadOnlyList<TenantCellPlacementDto>> ListPlacementsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,cell_code,region_code,routing_version,retention_months,legal_hold_active,status,row_version FROM enterprise.tenant_cell_placement WHERE tenant_id=@tenant ORDER BY updated_at DESC LIMIT @lim",
            ReadPlc, ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<TenantCellPlacementDto?> GetPlacementAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,cell_code,region_code,routing_version,retention_months,legal_hold_active,status,row_version FROM enterprise.tenant_cell_placement WHERE tenant_id=@tenant AND id=@id",
            ReadPlc, ct, T(new SqlParam("id", id)));
    public Task InsertPlacementAsync(TenantCellPlacementDto d, Guid by, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO enterprise.tenant_cell_placement (tenant_id,id,cell_code,region_code,routing_version,retention_months,legal_hold_active,status,updated_by) VALUES (@tenant,@id,@cc,@rc,@rv,@rm,@lh,@st,@by)",
            ct, T(new SqlParam("id", d.Id), new SqlParam("cc", d.CellCode), new SqlParam("rc", d.RegionCode), new SqlParam("rv", d.RoutingVersion), new SqlParam("rm", d.RetentionMonths), new SqlParam("lh", d.LegalHoldActive), new SqlParam("st", d.Status), new SqlParam("by", by)));
    public async Task UpdatePlacementAsync(TenantCellPlacementDto d, Guid by, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE enterprise.tenant_cell_placement SET routing_version=@rv,status=@st,updated_by=@by,row_version=row_version+1 WHERE tenant_id=@tenant AND id=@id AND row_version=@ver",
            ct, T(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("rv", d.RoutingVersion), new SqlParam("st", d.Status), new SqlParam("by", by))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<BreakGlassGrantDto?> GetBreakGlassAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,grantee_user_id,permission_key,reason,duration_minutes,status,requested_by,approved_by,row_version FROM enterprise.break_glass_grant WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            r => new BreakGlassGrantDto(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetString(5), r.GetGuid(6), r.IsDBNull(7) ? null : r.GetGuid(7), r.GetInt64(8)), ct, C(new SqlParam("id", id)));
    public Task InsertBreakGlassAsync(BreakGlassGrantDto d, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO enterprise.break_glass_grant (tenant_id,company_id,id,grantee_user_id,permission_key,reason,duration_minutes,status,requested_by) VALUES (@tenant,@company,@id,@gu,@pk,@rs,@dm,@st,@rb)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("gu", d.GranteeUserId), new SqlParam("pk", d.PermissionKey), new SqlParam("rs", d.Reason), new SqlParam("dm", d.DurationMinutes), new SqlParam("st", d.Status), new SqlParam("rb", d.RequestedBy)));
    public async Task UpdateBreakGlassAsync(BreakGlassGrantDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE enterprise.break_glass_grant SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<EnterpriseLedgerItemDto>> ListLedgerItemsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,capability_id,domain_kind,reference_no,currency_code,principal_amount,adjustment_amount,status,created_by,approved_by,row_version FROM enterprise.enterprise_ledger_item WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadLed, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<EnterpriseLedgerItemDto?> GetLedgerItemAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,capability_id,domain_kind,reference_no,currency_code,principal_amount,adjustment_amount,status,created_by,approved_by,row_version FROM enterprise.enterprise_ledger_item WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadLed, ct, C(new SqlParam("id", id)));
    public Task InsertLedgerItemAsync(EnterpriseLedgerItemDto d, decimal p, decimal a, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO enterprise.enterprise_ledger_item (tenant_id,company_id,id,capability_id,domain_kind,reference_no,currency_code,principal_amount,adjustment_amount,status,created_by) VALUES (@tenant,@company,@id,@ci,@dk,@rn,@cc,@pa,@aa,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ci", d.CapabilityId), new SqlParam("dk", d.DomainKind), new SqlParam("rn", d.ReferenceNo), new SqlParam("cc", d.CurrencyCode), new SqlParam("pa", p, NpgsqlDbType.Numeric), new SqlParam("aa", a, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateLedgerItemAsync(EnterpriseLedgerItemDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE enterprise.enterprise_ledger_item SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static TenantCellPlacementDto ReadPlc(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt64(3), r.GetInt32(4), r.GetBoolean(5), r.GetString(6), r.GetInt64(7));
    private static EnterpriseLedgerItemDto ReadLed(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetGuid(8), r.IsDBNull(9) ? null : r.GetGuid(9), r.GetInt64(10));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
    private SqlParam[] T(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), .. extra];
}

public static class EnterpriseExtensionsInfrastructureModule
{
    public static IServiceCollection AddEnterpriseExtensionsModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, EnterpriseExtPermissionModule>();
        services.AddScoped<IEnterpriseExtensionsStore, EnterpriseExtensionsStore>();
        services.AddScoped<EnterpriseExtensionsService>();
        return services;
    }
}
