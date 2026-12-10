using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Governance;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Governance;

/// <summary>IAM-04: đánh giá phạm vi B/O (chi nhánh/kho/own) trong company transaction hiện hành.</summary>
[Capability("IAM-04")]
public sealed class AbacScopeEvaluator(ErpDbContext db, IExecutionScopeAccessor scopes) : IAbacScopeEvaluator
{
    public async Task<IReadOnlySet<Guid>?> GetAllowedWarehouseIdsAsync(CancellationToken ct)
    {
        var rows = await db.QueryAsync(
            "SELECT g.warehouse_id FROM identity.data_scope_grant g "
            + "JOIN identity.membership m ON m.tenant_id = g.tenant_id AND m.id = g.membership_id "
            + "WHERE g.tenant_id = @tenant AND g.company_id = @company AND m.user_id = @user "
            + "AND m.state = 'active' AND g.state = 'active' AND g.scope_kind = 'warehouse' AND g.warehouse_id IS NOT NULL",
            r => r.GetGuid(0), ct, Params()).ConfigureAwait(false);
        return rows.Count == 0 ? null : rows.ToHashSet();
    }

    public async Task<IReadOnlySet<Guid>?> GetAllowedOrgUnitIdsAsync(CancellationToken ct)
    {
        var rows = await db.QueryAsync(
            "SELECT g.org_unit_id FROM identity.data_scope_grant g "
            + "JOIN identity.membership m ON m.tenant_id = g.tenant_id AND m.id = g.membership_id "
            + "WHERE g.tenant_id = @tenant AND g.company_id = @company AND m.user_id = @user "
            + "AND m.state = 'active' AND g.state = 'active' AND g.scope_kind = 'branch' AND g.org_unit_id IS NOT NULL",
            r => r.GetGuid(0), ct, Params()).ConfigureAwait(false);
        return rows.Count == 0 ? null : rows.ToHashSet();
    }

    public async Task RequireWarehouseAccessAsync(Guid warehouseId, CancellationToken ct)
    {
        var allowed = await GetAllowedWarehouseIdsAsync(ct).ConfigureAwait(false);
        if (allowed is not null && !allowed.Contains(warehouseId))
            throw new ErpException(PlatformErrors.NotFound("warehouse"));
    }

    public async Task RequireOrgUnitAccessAsync(Guid orgUnitId, CancellationToken ct)
    {
        var allowed = await GetAllowedOrgUnitIdsAsync(ct).ConfigureAwait(false);
        if (allowed is not null && !allowed.Contains(orgUnitId))
            throw new ErpException(PlatformErrors.NotFound("org unit"));
    }

    private SqlParam[] Params() =>
    [
        new SqlParam("tenant", scopes.Current.RequiredTenant.Value),
        new SqlParam("company", scopes.Current.RequiredCompany.Value),
        new SqlParam("user", scopes.Current.RequiredUser.Value),
    ];
}
