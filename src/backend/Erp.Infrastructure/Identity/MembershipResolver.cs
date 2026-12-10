using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Identity;
using Erp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Erp.Infrastructure.Identity;

/// <summary>
/// FND-05/IAM-01: dựng ExecutionScope từ danh tính IdP đã xác minh + membership/role assignment hiện hành.
/// Tenant/company từ route chỉ được dùng làm context đọc tạm (bootstrap) để kiểm membership; không khớp → null (404).
/// </summary>
[Capability("FND-05")]
[Capability("IAM-01")]
public sealed class MembershipResolver(ErpDbContext db, ErpInfrastructureOptions options, IIdGenerator ids, ISessionRegistry sessions) : IMembershipResolver
{
    private const int MaxTenantsInSession = 50;

    private const string MembershipSql =
        "SELECT EXISTS (SELECT 1 FROM platform.tenant t "
        + "JOIN platform.tenant_placement p ON p.tenant_id = t.id AND p.cell_id = @cell AND p.state = 'active' "
        + "JOIN identity.membership m ON m.tenant_id = t.id AND m.user_id = @user AND m.state = 'active' "
        + "AND m.effective_from <= now() AND (m.effective_to IS NULL OR m.effective_to > now()) "
        + "WHERE t.id = @tenant AND t.state = 'active' "
        + "AND (@company::uuid IS NULL OR EXISTS (SELECT 1 FROM platform.company c WHERE c.tenant_id = t.id AND c.id = @company AND c.state <> 'closed')) "
        + "AND EXISTS (SELECT 1 FROM identity.role_assignment ra WHERE ra.tenant_id = t.id AND ra.membership_id = m.id AND ra.state = 'active' "
        + "AND EXISTS (SELECT 1 FROM identity.role r WHERE r.tenant_id = ra.tenant_id AND r.id = ra.role_id AND r.state = 'active') "
        + "AND ra.effective_from <= now() AND (ra.effective_to IS NULL OR ra.effective_to > now()) "
        + "AND (ra.scope_type = 'tenant' OR @company::uuid IS NULL OR ra.scope_company_id = @company)))";

    public async Task<ExecutionScope?> ResolveCompanyScopeAsync(AuthenticatedPrincipal principal, Guid tenantId, Guid companyId, string correlationId, CancellationToken cancellationToken)
    {
        var user = await FindUserAsync(principal, correlationId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        var candidate = ExecutionScope.ForCompany(new TenantId(tenantId), new CompanyId(companyId), user.Value, correlationId);
        return await HasMembershipAsync(candidate, companyId, principal, cancellationToken).ConfigureAwait(false) ? candidate : null;
    }

    public async Task<ExecutionScope?> ResolveTenantScopeAsync(AuthenticatedPrincipal principal, Guid tenantId, string correlationId, CancellationToken cancellationToken)
    {
        var user = await FindUserAsync(principal, correlationId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        var candidate = ExecutionScope.ForTenant(new TenantId(tenantId), user.Value, correlationId);
        return await HasMembershipAsync(candidate, null, principal, cancellationToken).ConfigureAwait(false) ? candidate : null;
    }

    public async Task<SessionSummary?> GetSessionAsync(AuthenticatedPrincipal principal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(principal);
        var correlation = Guid.NewGuid().ToString("N");
        var cellScope = ExecutionScope.ForCell(options.CellId, "bff", correlation);

        // JIT: danh tính IdP đã xác minh → user_account control-plane (không cấp membership/quyền).
        (Guid Id, string Name)? user;
        List<Guid> tenants;
        using (db.UseBootstrapScope(cellScope))
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var verifiedEmail = principal.EmailVerified && !string.IsNullOrWhiteSpace(principal.Email) ? principal.Email.Trim().ToLowerInvariant() : null;
            user = await db.QuerySingleOrDefaultAsync<(Guid, string)?>(
                "INSERT INTO identity.user_account (id, issuer, subject, display_name, email) VALUES (@id, @issuer, @subject, @name, @email) "
                + "ON CONFLICT (issuer, subject) DO UPDATE SET display_name = EXCLUDED.display_name, email = coalesce(EXCLUDED.email, identity.user_account.email), updated_at = now() "
                + "WHERE identity.user_account.state = 'active' RETURNING id, display_name",
                r => ((Guid, string)?)(r.GetGuid(0), r.GetString(1)),
                cancellationToken,
                new SqlParam("id", ids.NewId()),
                new SqlParam("issuer", principal.Issuer),
                new SqlParam("subject", principal.Subject),
                new SqlParam("name", string.IsNullOrWhiteSpace(principal.DisplayName) ? principal.Subject : principal.DisplayName),
                SqlParam.Text("email", verifiedEmail)).ConfigureAwait(false);
            if (user is null)
            {
                return null;
            }

            tenants = await db.QueryAsync(
                "SELECT d.tenant_id FROM identity.membership_directory d JOIN platform.tenant_placement p ON p.tenant_id = d.tenant_id "
                + "WHERE d.user_id = @user AND d.state = 'active' AND p.cell_id = @cell AND p.state = 'active' ORDER BY d.tenant_id LIMIT @limit",
                r => r.GetGuid(0),
                cancellationToken,
                new SqlParam("user", user.Value.Id),
                new SqlParam("cell", options.CellId),
                new SqlParam("limit", MaxTenantsInSession)).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        var memberships = new List<TenantMembershipSummary>();
        foreach (var tenantId in tenants)
        {
            var scope = ExecutionScope.ForTenant(new TenantId(tenantId), new UserId(user.Value.Id), correlation);
            using (db.UseBootstrapScope(scope))
            {
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
                var tenantName = await db.QuerySingleOrDefaultAsync(
                    "SELECT name FROM platform.tenant WHERE id = @tenant AND state = 'active'",
                    r => r.GetString(0),
                    cancellationToken,
                    new SqlParam("tenant", tenantId)).ConfigureAwait(false);
                if (tenantName is not null && await HasMembershipCoreAsync(scope, null, cancellationToken).ConfigureAwait(false)
                    && await sessions.UseTenantAsync(principal, tenantId, user.Value.Id, false, cancellationToken).ConfigureAwait(false))
                {
                    var companies = await db.QueryAsync(
                        "SELECT c.id, c.code, c.legal_name FROM platform.company c WHERE c.tenant_id = @tenant AND c.state <> 'closed' "
                        + "AND EXISTS (SELECT 1 FROM identity.membership m JOIN identity.role_assignment ra ON ra.tenant_id = m.tenant_id AND ra.membership_id = m.id "
                        + "JOIN identity.role r ON r.tenant_id = ra.tenant_id AND r.id = ra.role_id AND r.state = 'active' "
                        + "WHERE m.tenant_id = c.tenant_id AND m.user_id = @user AND m.state = 'active' AND ra.state = 'active' "
                        + "AND m.effective_from <= now() AND (m.effective_to IS NULL OR m.effective_to > now()) "
                        + "AND ra.effective_from <= now() AND (ra.effective_to IS NULL OR ra.effective_to > now()) "
                        + "AND (ra.scope_type = 'tenant' OR ra.scope_company_id = c.id)) ORDER BY c.code LIMIT 200",
                        r => new CompanySummary(r.GetGuid(0), r.GetString(1), r.GetString(2)),
                        cancellationToken,
                        new SqlParam("tenant", tenantId),
                        new SqlParam("user", user.Value.Id)).ConfigureAwait(false);
                    memberships.Add(new TenantMembershipSummary(tenantId, tenantName, companies));
                }

                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        return new SessionSummary(user.Value.Id, user.Value.Name, memberships);
    }

    private async Task<UserId?> FindUserAsync(AuthenticatedPrincipal principal, string correlationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(principal);
        using (db.UseBootstrapScope(ExecutionScope.ForCell(options.CellId, "bff", correlationId)))
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var id = await db.QuerySingleOrDefaultAsync(
                "SELECT id FROM identity.user_account WHERE issuer = @issuer AND subject = @subject AND state = 'active'",
                r => r.GetGuid(0),
                cancellationToken,
                new SqlParam("issuer", principal.Issuer),
                new SqlParam("subject", principal.Subject)).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return id == Guid.Empty ? null : new UserId(id);
        }
    }

    private async Task<bool> HasMembershipAsync(ExecutionScope candidate, Guid? companyId, AuthenticatedPrincipal principal, CancellationToken cancellationToken)
    {
        // Internal tenant bootstrap permits the IAM policy lock; SQL still checks the requested company explicitly.
        using (db.UseBootstrapScope(ExecutionScope.ForTenant(candidate.RequiredTenant, candidate.RequiredUser, candidate.CorrelationId)))
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var ok = await HasMembershipCoreAsync(candidate, companyId, cancellationToken).ConfigureAwait(false);
            if (ok)
            {
                // Serialize binding creation/touch against membership/grant/session reduction, then recheck authority.
                await db.ExecuteAsync("INSERT INTO identity.policy_lock (tenant_id) VALUES (@tenant) ON CONFLICT DO NOTHING", cancellationToken,
                    new SqlParam("tenant", candidate.RequiredTenant.Value)).ConfigureAwait(false);
                await db.QuerySingleOrDefaultAsync("SELECT tenant_id FROM identity.policy_lock WHERE tenant_id = @tenant FOR SHARE", r => r.GetGuid(0), cancellationToken,
                    new SqlParam("tenant", candidate.RequiredTenant.Value)).ConfigureAwait(false);
                ok = await HasMembershipCoreAsync(candidate, companyId, cancellationToken).ConfigureAwait(false)
                    && await sessions.UseTenantAsync(principal, candidate.RequiredTenant.Value, candidate.RequiredUser.Value, true, cancellationToken).ConfigureAwait(false);
            }
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return ok;
        }
    }

    private async Task<bool> HasMembershipCoreAsync(ExecutionScope candidate, Guid? companyId, CancellationToken cancellationToken)
        => await db.QuerySingleOrDefaultAsync(
            MembershipSql,
            r => r.GetBoolean(0),
            cancellationToken,
            new SqlParam("cell", options.CellId),
            new SqlParam("user", candidate.RequiredUser.Value),
            new SqlParam("tenant", candidate.RequiredTenant.Value),
            SqlParam.Uuid("company", companyId)).ConfigureAwait(false);
}
