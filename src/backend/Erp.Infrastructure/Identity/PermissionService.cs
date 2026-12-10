using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Identity;

/// <summary>
/// Policy service nội bộ (ADR-015): grant = role_permission của role được gán cho membership active, scope tenant hoặc đúng company,
/// trong hiệu lực. Deny-by-default; key phải có trong registry. Đánh giá trong transaction hiện hành, không cache quyết định.
/// Service identity (không user) không có grant ở S1.
/// </summary>
[Capability("IAM-03")]
public sealed class PermissionService(ErpDbContext db, IExecutionScopeAccessor scopeAccessor, PermissionCatalog catalog, ErpInfrastructureOptions options) : IPermissionService
{
    private const string GrantSql =
        "SELECT DISTINCT rp.permission_key FROM identity.membership m "
        + "JOIN identity.user_account u ON u.id = m.user_id AND u.state = 'active' "
        + "JOIN platform.tenant t ON t.id = m.tenant_id AND t.state = 'active' "
        + "JOIN platform.tenant_placement p ON p.tenant_id = t.id AND p.cell_id = @cell AND p.state = 'active' "
        + "JOIN identity.role_assignment ra ON ra.tenant_id = m.tenant_id AND ra.membership_id = m.id "
        + "JOIN identity.role r ON r.tenant_id = ra.tenant_id AND r.id = ra.role_id "
        + "JOIN identity.role_permission rp ON rp.tenant_id = ra.tenant_id AND rp.role_id = ra.role_id "
        + "WHERE m.tenant_id = @tenant AND m.user_id = @user AND m.state = 'active' "
        + "AND m.effective_from <= now() AND (m.effective_to IS NULL OR m.effective_to > now()) "
        + "AND ra.state = 'active' AND ra.effective_from <= now() AND (ra.effective_to IS NULL OR ra.effective_to > now()) "
        + "AND (NOT ra.requires_approval OR (ra.approved_by IS NOT NULL AND ra.approved_by <> ra.granted_by)) "
        + "AND r.state = 'active' "
        + "AND (@company::uuid IS NULL OR EXISTS (SELECT 1 FROM platform.company c WHERE c.tenant_id = m.tenant_id AND c.id = @company AND c.state <> 'closed')) "
        + "AND (ra.scope_type = 'tenant' OR (ra.scope_type = 'company' AND ra.scope_company_id = @company))";

    public async Task<bool> HasAsync(PermissionKey permission, CancellationToken cancellationToken)
    {
        if (!catalog.IsRegistered(permission))
        {
            return false;
        }

        var granted = await GetEffectiveAsync(cancellationToken).ConfigureAwait(false);
        return granted.Contains(permission.Value);
    }

    public async Task RequireAsync(PermissionKey permission, CancellationToken cancellationToken)
    {
        if (!await HasAsync(permission, cancellationToken).ConfigureAwait(false))
        {
            throw new ErpException(PlatformErrors.Forbidden(permission.Value));
        }
    }

    public async Task<IReadOnlyCollection<string>> GetEffectiveAsync(CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Current;
        if (scope.User is not { } user || scope.Tenant is not { } tenant)
        {
            return [];
        }

        var keys = await db.QueryAsync(
            GrantSql,
            r => r.GetString(0),
            cancellationToken,
            new SqlParam("tenant", tenant.Value),
            new SqlParam("user", user.Value),
            new SqlParam("cell", options.CellId),
            SqlParam.Uuid("company", scope.Company?.Value)).ConfigureAwait(false);
        return keys.Where(k => catalog.IsRegistered(new PermissionKey(k))).ToHashSet(StringComparer.Ordinal);
    }
}
