using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Governance;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Governance;

public sealed class GovernanceStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IGovernanceStore
{
    private const string ScopeSelect =
        "SELECT g.id, g.membership_id, u.display_name, g.scope_kind, g.org_unit_id, o.code, g.warehouse_id, w.code, g.state, g.granted_by, g.reason, g.row_version "
        + "FROM identity.data_scope_grant g JOIN identity.membership m ON m.tenant_id = g.tenant_id AND m.id = g.membership_id "
        + "JOIN identity.user_account u ON u.id = m.user_id "
        + "LEFT JOIN platform.org_unit o ON o.tenant_id = g.tenant_id AND o.company_id = g.company_id AND o.id = g.org_unit_id "
        + "LEFT JOIN platform.warehouse w ON w.tenant_id = g.tenant_id AND w.company_id = g.company_id AND w.id = g.warehouse_id "
        + "WHERE g.tenant_id = @tenant AND g.company_id = @company ";

    public async Task<IReadOnlyList<DataScopeGrant>> ListDataScopesAsync(Guid? membershipId, int limit, CancellationToken ct)
        => await db.QueryAsync(ScopeSelect + "AND (@member::uuid IS NULL OR g.membership_id = @member) ORDER BY g.id LIMIT @limit",
            ReadScope, ct, C(SqlParam.Uuid("member", membershipId), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<DataScopeGrant?> GetDataScopeAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(ScopeSelect + "AND g.id = @id", ReadScope, ct, C(new SqlParam("id", id)));

    public Task InsertDataScopeAsync(DataScopeGrant g, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO identity.data_scope_grant (tenant_id, company_id, id, membership_id, scope_kind, org_unit_id, warehouse_id, state, granted_by, reason) "
            + "VALUES (@tenant, @company, @id, @member, @kind, @org, @wh, 'active', @actor, @reason)",
            ct, C(new SqlParam("id", g.Id), new SqlParam("member", g.MembershipId), new SqlParam("kind", g.ScopeKind),
                SqlParam.Uuid("org", g.OrgUnitId), SqlParam.Uuid("wh", g.WarehouseId), new SqlParam("actor", g.GrantedBy), new SqlParam("reason", g.Reason)));

    public async Task RevokeDataScopeAsync(DataScopeGrant g, string reason, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync(
            "UPDATE identity.data_scope_grant SET state = 'revoked', revoked_by = @actor, revoked_at = clock_timestamp(), row_version = row_version + 1 "
            + "WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver AND state = 'active'",
            ct, C(new SqlParam("id", g.Id), new SqlParam("ver", g.Version), new SqlParam("actor", scopes.Current.RequiredUser.Value))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<FieldMaskingRule>> ListFieldPoliciesAsync(CancellationToken ct)
        => await db.QueryAsync(
            "SELECT field_key, classification, mask_strategy, unmask_permission_key, mandatory, row_version, reason FROM identity.field_masking_policy WHERE tenant_id = @tenant",
            r => new FieldMaskingRule(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetBoolean(4), r.GetInt64(5), r.GetString(6)),
            ct, T()).ConfigureAwait(false);

    public Task UpsertFieldPolicyAsync(FieldMaskingRule r, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO identity.field_masking_policy (tenant_id, field_key, classification, mask_strategy, unmask_permission_key, mandatory, updated_by, reason, row_version) "
            + "VALUES (@tenant, @key, @cls, @strat, @perm, @mand, @actor, @reason, @ver) "
            + "ON CONFLICT (tenant_id, field_key) DO UPDATE SET mask_strategy = EXCLUDED.mask_strategy, updated_by = EXCLUDED.updated_by, reason = EXCLUDED.reason, updated_at = clock_timestamp(), row_version = EXCLUDED.row_version",
            ct, T(new SqlParam("key", r.FieldKey), new SqlParam("cls", r.Classification), new SqlParam("strat", r.MaskStrategy),
                new SqlParam("perm", r.UnmaskPermissionKey), new SqlParam("mand", r.Mandatory), new SqlParam("actor", scopes.Current.RequiredUser.Value),
                new SqlParam("reason", r.Reason), new SqlParam("ver", r.Version)));

    public async Task<IReadOnlyList<(string RuleId, string Enforcement, bool Enabled, long Version)>> ListSodOverridesAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT rule_id, enforcement, enabled, row_version FROM identity.sod_rule_config WHERE tenant_id = @tenant",
            r => (r.GetString(0), r.GetString(1), r.GetBoolean(2), r.GetInt64(3)), ct, T()).ConfigureAwait(false);

    public async Task UpsertSodOverrideAsync(string ruleId, string enforcement, bool enabled, long expectedVersion, string reason, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync(
            "INSERT INTO identity.sod_rule_config (tenant_id, rule_id, enforcement, enabled, updated_by, reason, row_version) "
            + "VALUES (@tenant, @id, @enf, @en, @actor, @reason, 2) "
            + "ON CONFLICT (tenant_id, rule_id) DO UPDATE SET enforcement = EXCLUDED.enforcement, enabled = EXCLUDED.enabled, updated_by = EXCLUDED.updated_by, "
            + "reason = EXCLUDED.reason, updated_at = clock_timestamp(), row_version = identity.sod_rule_config.row_version + 1 "
            + "WHERE identity.sod_rule_config.row_version = @ver",
            ct, T(new SqlParam("id", ruleId), new SqlParam("enf", enforcement), new SqlParam("en", enabled),
                new SqlParam("actor", scopes.Current.RequiredUser.Value), new SqlParam("reason", reason), new SqlParam("ver", expectedVersion))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private const string ExcSelect =
        "SELECT e.id, e.rule_id, e.membership_id, u.display_name, m.user_id, e.scope_company_id, c.code, e.compensating_control, e.reason, "
        + "e.effective_from, e.expires_at, CASE WHEN e.status = 'approved' AND e.expires_at <= clock_timestamp() THEN 'expired' ELSE e.status END, "
        + "e.requested_by, e.approved_by, e.checksum, e.row_version "
        + "FROM identity.sod_exception e JOIN identity.membership m ON m.tenant_id = e.tenant_id AND m.id = e.membership_id "
        + "JOIN identity.user_account u ON u.id = m.user_id "
        + "LEFT JOIN platform.company c ON c.tenant_id = e.tenant_id AND c.id = e.scope_company_id WHERE e.tenant_id = @tenant ";

    public async Task<IReadOnlyList<SodExceptionRecord>> ListSodExceptionsAsync(Guid? afterId, int limit, CancellationToken ct)
        => await db.QueryAsync(ExcSelect + "AND (@after::uuid IS NULL OR e.id > @after) ORDER BY e.id LIMIT @limit",
            ReadExc, ct, T(SqlParam.Uuid("after", afterId), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<SodExceptionRecord?> GetSodExceptionAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(ExcSelect + "AND e.id = @id", ReadExc, ct, T(new SqlParam("id", id)));

    public Task InsertSodExceptionAsync(SodExceptionRecord e, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO identity.sod_exception (tenant_id, id, rule_id, membership_id, scope_company_id, compensating_control, reason, effective_from, expires_at, status, requested_by, checksum) "
            + "VALUES (@tenant, @id, @rule, @member, @company, @cc, @reason, @from, @exp, 'pending_approval', @actor, @checksum)",
            ct, T(new SqlParam("id", e.Id), new SqlParam("rule", e.RuleId), new SqlParam("member", e.MembershipId), SqlParam.Uuid("company", e.CompanyId),
                new SqlParam("cc", e.CompensatingControl), new SqlParam("reason", e.Reason), SqlParam.Timestamp("from", e.EffectiveFrom),
                SqlParam.Timestamp("exp", e.ExpiresAt), new SqlParam("actor", e.RequestedBy), new SqlParam("checksum", e.Checksum)));

    public async Task SetSodExceptionStateAsync(SodExceptionRecord e, string state, Guid? approvedBy, string reason, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync(
            "UPDATE identity.sod_exception SET status = @st, approved_by = coalesce(@app, approved_by), approved_at = CASE WHEN @app::uuid IS NOT NULL THEN clock_timestamp() ELSE approved_at END, "
            + "revoked_by = CASE WHEN @st = 'revoked' THEN @actor ELSE revoked_by END, revoked_at = CASE WHEN @st = 'revoked' THEN clock_timestamp() ELSE revoked_at END, "
            + "revoked_reason = CASE WHEN @st = 'revoked' THEN @reason ELSE revoked_reason END WHERE tenant_id = @tenant AND id = @id AND row_version = @ver",
            ct, T(new SqlParam("id", e.Id), new SqlParam("ver", e.Version), new SqlParam("st", state), SqlParam.Uuid("app", approvedBy),
                new SqlParam("actor", scopes.Current.RequiredUser.Value), new SqlParam("reason", reason))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static SodExceptionRecord ReadExc(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), r.GetGuid(4), r.GetNullableGuid(5), r.GetNullableString(6), r.GetString(7), r.GetString(8), r.GetFieldValue<DateTimeOffset>(9), r.GetFieldValue<DateTimeOffset>(10), r.GetString(11), r.GetGuid(12), r.GetNullableGuid(13), r.GetString(14), r.GetInt64(15));
    private SqlParam[] T(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static DataScopeGrant ReadScope(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetNullableGuid(4), r.GetNullableString(5), r.GetNullableGuid(6), r.GetNullableString(7), r.GetString(8), r.GetGuid(9), r.GetString(10), r.GetInt64(11));
}
