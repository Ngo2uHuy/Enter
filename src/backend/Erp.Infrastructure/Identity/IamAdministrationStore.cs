using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Identity;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Identity;

public sealed class IamAdministrationStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IIamAdministrationStore
{
    private const string RoleColumns = "r.id, r.code, r.name, r.row_version, r.policy_version, r.last_revision, r.state, ARRAY(SELECT rp.permission_key FROM identity.role_permission rp WHERE rp.tenant_id = r.tenant_id AND rp.role_id = r.id ORDER BY rp.permission_key)";
    private const string ChangeColumns = "id, role_id, revision, base_policy_version, name, permission_keys, requires_approval, status, proposed_by, checksum, reason";
    private const string GrantColumns = "a.id, a.membership_id, m.user_id, a.role_id, a.role_policy_version, a.scope_company_id, a.effective_from, a.effective_to, a.state, a.row_version, a.requires_approval, a.granted_by, a.approved_by, a.checksum, a.reason, u.display_name, r.code, r.name, c.code, c.legal_name, r.policy_version, a.revoked_by, a.revoked_at, a.revoked_reason";
    private const string GrantFrom = " FROM identity.role_assignment a JOIN identity.membership m ON m.tenant_id = a.tenant_id AND m.id = a.membership_id "
        + "JOIN identity.user_account u ON u.id = m.user_id JOIN identity.role r ON r.tenant_id = a.tenant_id AND r.id = a.role_id "
        + "LEFT JOIN platform.company c ON c.tenant_id = a.tenant_id AND c.id = a.scope_company_id ";

    public async Task LockPolicyAsync(CancellationToken ct)
    {
        await db.ExecuteAsync("INSERT INTO identity.policy_lock (tenant_id) VALUES (@tenant) ON CONFLICT DO NOTHING", ct, P()).ConfigureAwait(false);
        await db.QuerySingleOrDefaultAsync("SELECT tenant_id FROM identity.policy_lock WHERE tenant_id = @tenant FOR UPDATE", r => r.GetGuid(0), ct, P()).ConfigureAwait(false);
    }
    public async Task<IReadOnlyList<IamRole>> ListRolesAsync(string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT " + RoleColumns + " FROM identity.role r WHERE r.tenant_id = @tenant AND (@after::text IS NULL OR r.code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY r.code COLLATE \"C\" LIMIT @limit",
            Role, ct, P(SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);
    public Task<IamRole?> GetRoleAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT " + RoleColumns + " FROM identity.role r WHERE r.tenant_id = @tenant AND r.id = @id", Role, ct, P(new SqlParam("id", id)));
    public async Task<IReadOnlyList<IamRoleChange>> ListRoleChangesAsync(Guid roleId, long? before, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT " + ChangeColumns + " FROM identity.role_revision WHERE tenant_id = @tenant AND role_id = @role AND (@before::bigint IS NULL OR revision < @before) ORDER BY revision DESC LIMIT @limit",
            Change, ct, P(new SqlParam("role", roleId), new SqlParam("before", before, NpgsqlDbType.Bigint), new SqlParam("limit", limit))).ConfigureAwait(false);
    public Task<IamRoleChange?> GetRoleChangeAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT " + ChangeColumns + " FROM identity.role_revision WHERE tenant_id = @tenant AND id = @id", Change, ct, P(new SqlParam("id", id)));
    public Task CreateRoleAsync(IamRole role, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO identity.role (tenant_id, id, code, name, policy_version, last_revision) VALUES (@tenant, @id, @code, @name, 0, 0)",
            ct, P(new SqlParam("id", role.Id), new SqlParam("code", role.Code), new SqlParam("name", role.Name)));
    public async Task InsertRoleChangeAsync(IamRoleChange change, CancellationToken ct)
    {
        await db.ExecuteAsync("UPDATE identity.role_revision SET status = 'superseded' WHERE tenant_id = @tenant AND role_id = @role AND status = 'pending_approval'",
            ct, P(new SqlParam("role", change.RoleId))).ConfigureAwait(false);
        await db.ExecuteAsync("INSERT INTO identity.role_revision (tenant_id, id, role_id, revision, base_policy_version, name, permission_keys, requires_approval, status, proposed_by, checksum, reason) "
            + "VALUES (@tenant, @id, @role, @revision, @base, @name, @keys, @sensitive, @status, @actor, @checksum, @reason)",
            ct, P(new SqlParam("id", change.Id), new SqlParam("role", change.RoleId), new SqlParam("revision", change.Revision), new SqlParam("base", change.BasePolicyVersion),
                new SqlParam("name", change.Name), Strings("keys", change.Permissions), new SqlParam("sensitive", change.RequiresApproval), new SqlParam("status", change.Status),
                new SqlParam("actor", change.ProposedBy), new SqlParam("checksum", change.Checksum), new SqlParam("reason", change.Reason))).ConfigureAwait(false);
        var updated = await db.ExecuteAsync("UPDATE identity.role SET last_revision = @revision WHERE tenant_id = @tenant AND id = @role AND policy_version = @base AND greatest(last_revision, policy_version) + 1 = @revision",
            ct, P(new SqlParam("role", change.RoleId), new SqlParam("revision", change.Revision), new SqlParam("base", change.BasePolicyVersion))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }
    public async Task ApplyRoleChangeAsync(IamRoleChange change, CancellationToken ct)
    {
        await db.ExecuteAsync("UPDATE identity.role_revision SET status = 'superseded' WHERE tenant_id = @tenant AND role_id = @role AND id <> @id AND status = 'active'",
            ct, P(new SqlParam("role", change.RoleId), new SqlParam("id", change.Id))).ConfigureAwait(false);
        if (change.RequiresApproval)
        {
            await db.ExecuteAsync("UPDATE identity.role_revision SET status = 'active', approved_by = @actor, approved_at = now() WHERE tenant_id = @tenant AND id = @id AND status = 'pending_approval'",
                ct, P(new SqlParam("id", change.Id), new SqlParam("actor", scopes.Current.RequiredUser.Value))).ConfigureAwait(false);
        }
        await db.ExecuteAsync("DELETE FROM identity.role_permission WHERE tenant_id = @tenant AND role_id = @role", ct, P(new SqlParam("role", change.RoleId))).ConfigureAwait(false);
        await db.ExecuteAsync("INSERT INTO identity.role_permission (tenant_id, role_id, permission_key) SELECT @tenant, @role, unnest(@keys::text[])",
            ct, P(new SqlParam("role", change.RoleId), Strings("keys", change.Permissions))).ConfigureAwait(false);
        var updated = await db.ExecuteAsync("UPDATE identity.role SET name = @name, policy_version = @revision WHERE tenant_id = @tenant AND id = @role AND state = 'active' AND policy_version = @base AND last_revision = @revision",
            ct, P(new SqlParam("role", change.RoleId), new SqlParam("name", change.Name), new SqlParam("revision", change.Revision), new SqlParam("base", change.BasePolicyVersion))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }
    public async Task RetireRoleAsync(IamRole role, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync("UPDATE identity.role SET state = 'retired' WHERE tenant_id = @tenant AND id = @id AND row_version = @version", ct, P(new SqlParam("id", role.Id), new SqlParam("version", role.Version))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }
    public async Task<bool> UserHasRoleAsync(Guid userId, Guid roleId, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM identity.role_assignment a JOIN identity.membership m ON m.tenant_id = a.tenant_id AND m.id = a.membership_id "
            + "WHERE a.tenant_id = @tenant AND m.user_id = @user AND a.role_id = @role AND a.state = 'active' AND (a.effective_to IS NULL OR a.effective_to > now()) AND m.state = 'active')",
            r => r.GetBoolean(0), ct, P(new SqlParam("user", userId), new SqlParam("role", roleId))).ConfigureAwait(false);

    public async Task<IReadOnlyList<IamConflict>> FindConflictsAsync(Guid? replacedRoleId, IReadOnlyList<string> candidatePermissions,
        IamGrant? candidateGrant, IReadOnlyList<SodRule> rules, CancellationToken ct)
    {
        if (rules.Count == 0) return [];
        return await db.QueryAsync(
            "WITH rule AS (SELECT * FROM unnest(@ruleIds::text[], @firstKeys::text[], @secondKeys::text[]) AS z(rule_id, first_key, second_key)), "
            + "effective AS (SELECT a.membership_id, a.scope_company_id, greatest(a.effective_from, m.effective_from) starts, "
            + "least(coalesce(a.effective_to, 'infinity'::timestamptz), coalesce(m.effective_to, 'infinity'::timestamptz)) ends, k.permission_key "
            + "FROM identity.role_assignment a JOIN identity.membership m ON m.tenant_id = a.tenant_id AND m.id = a.membership_id "
            + "JOIN identity.role r ON r.tenant_id = a.tenant_id AND r.id = a.role_id AND r.state = 'active' "
            + "JOIN LATERAL (SELECT unnest(@candidate::text[]) permission_key WHERE a.role_id = @replaced "
            + "UNION ALL SELECT rp.permission_key FROM identity.role_permission rp WHERE rp.tenant_id = a.tenant_id AND rp.role_id = a.role_id AND (@replaced::uuid IS NULL OR a.role_id <> @replaced)) k ON true "
            + "WHERE a.tenant_id = @tenant AND a.state = 'active' AND m.state = 'active' AND coalesce(a.effective_to, 'infinity'::timestamptz) > now() "
            + "AND ((@member::uuid IS NOT NULL AND a.membership_id = @member) OR (@member::uuid IS NULL AND EXISTS "
            + "(SELECT 1 FROM identity.role_assignment target WHERE target.tenant_id = a.tenant_id AND target.membership_id = a.membership_id AND target.role_id = @replaced AND target.state = 'active'))) "
            + "UNION ALL SELECT @member, @company, @from, coalesce(@to, 'infinity'::timestamptz), unnest(@candidate::text[]) WHERE @member::uuid IS NOT NULL) "
            + "SELECT DISTINCT z.rule_id, a.membership_id FROM rule z JOIN effective a ON a.permission_key = z.first_key "
            + "JOIN effective b ON b.membership_id = a.membership_id AND b.permission_key = z.second_key "
            + "WHERE (a.scope_company_id IS NULL OR b.scope_company_id IS NULL OR a.scope_company_id = b.scope_company_id) "
            + "AND greatest(a.starts, b.starts) < least(a.ends, b.ends) LIMIT 20",
            r => new IamConflict(r.GetString(0), r.GetGuid(1)), ct,
            P(Strings("ruleIds", rules.Select(rule => rule.RuleId)), Strings("firstKeys", rules.Select(rule => rule.First.Value)),
                Strings("secondKeys", rules.Select(rule => rule.Second.Value)), Strings("candidate", candidatePermissions),
                SqlParam.Uuid("replaced", replacedRoleId), SqlParam.Uuid("member", candidateGrant?.MembershipId), SqlParam.Uuid("company", candidateGrant?.CompanyId),
                SqlParam.Timestamp("from", candidateGrant?.EffectiveFrom), SqlParam.Timestamp("to", candidateGrant?.EffectiveTo))).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<IamMember>> ListMembersAsync(Guid? after, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT m.id, m.user_id, u.display_name, m.state, m.effective_from, m.effective_to, m.row_version, u.state "
            + "FROM identity.membership m JOIN identity.user_account u ON u.id = m.user_id WHERE m.tenant_id = @tenant AND (@after::uuid IS NULL OR m.id > @after) ORDER BY m.id LIMIT @limit",
            Member, ct, P(SqlParam.Uuid("after", after), new SqlParam("limit", limit))).ConfigureAwait(false);
    public Task<IamMember?> GetMemberAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT m.id, m.user_id, u.display_name, m.state, m.effective_from, m.effective_to, m.row_version, u.state "
            + "FROM identity.membership m JOIN identity.user_account u ON u.id = m.user_id WHERE m.tenant_id = @tenant AND m.id = @id", Member, ct, P(new SqlParam("id", id)));
    public Task<int> RevokeMemberGrantsAsync(Guid membershipId, string reason, CancellationToken ct)
        => db.ExecuteAsync("UPDATE identity.role_assignment SET state = 'revoked', revoked_by = @actor, revoked_at = clock_timestamp(), revoked_reason = @reason "
            + "WHERE tenant_id = @tenant AND membership_id = @id AND state IN ('active', 'pending_approval')", ct,
            P(new SqlParam("id", membershipId), new SqlParam("actor", scopes.Current.RequiredUser.Value), new SqlParam("reason", reason)));
    public async Task SetMemberStateAsync(IamMember member, string state, string reason, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync("UPDATE identity.membership SET state = @state, state_changed_by = @actor, state_changed_at = clock_timestamp(), state_reason = @reason "
            + "WHERE tenant_id = @tenant AND id = @id AND row_version = @version", ct,
            P(new SqlParam("state", state), new SqlParam("actor", scopes.Current.RequiredUser.Value), new SqlParam("reason", reason), new SqlParam("id", member.Id), new SqlParam("version", member.Version))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
        if (state == "ended")
        {
            await db.ExecuteAsync("UPDATE identity.membership_directory SET state = 'ended', updated_at = clock_timestamp() WHERE user_id = @user AND tenant_id = @tenant",
                ct, P(new SqlParam("user", member.UserId))).ConfigureAwait(false);
        }
    }
    public async Task<bool> CompanyExistsAsync(Guid id, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM platform.company WHERE tenant_id = @tenant AND id = @id AND state <> 'closed')", r => r.GetBoolean(0), ct, P(new SqlParam("id", id))).ConfigureAwait(false);
    public async Task<IReadOnlyList<IamGrant>> ListGrantsAsync(Guid? after, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT " + GrantColumns + GrantFrom
            + "WHERE a.tenant_id = @tenant AND (@after::uuid IS NULL OR a.id > @after) ORDER BY a.id LIMIT @limit", Grant, ct, P(SqlParam.Uuid("after", after), new SqlParam("limit", limit))).ConfigureAwait(false);
    public Task<IamGrant?> GetGrantAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT " + GrantColumns + GrantFrom
            + "WHERE a.tenant_id = @tenant AND a.id = @id", Grant, ct, P(new SqlParam("id", id)));
    public async Task<bool> GrantOverlapsAsync(IamGrant grant, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM identity.role_assignment WHERE tenant_id = @tenant AND id <> @id AND membership_id = @member AND role_id = @role "
            + "AND scope_company_id IS NOT DISTINCT FROM @company AND state IN ('active', 'pending_approval') "
            + "AND tstzrange(effective_from, effective_to, '[)') && tstzrange(@from, @to, '[)'))",
            r => r.GetBoolean(0), ct, GrantParams(grant)).ConfigureAwait(false);
    public Task InsertGrantAsync(IamGrant grant, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO identity.role_assignment (tenant_id, id, membership_id, role_id, role_policy_version, scope_type, scope_company_id, effective_from, effective_to, state, requires_approval, granted_by, checksum, reason) "
            + "VALUES (@tenant, @id, @member, @role, @policy, @scopeType, @company, @from, @to, @state, @sensitive, @actor, @checksum, @reason)", ct, GrantParams(grant));
    public async Task SetGrantStateAsync(IamGrant grant, string state, Guid? approvedBy, string reason, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync("UPDATE identity.role_assignment SET state = @newState, approved_by = coalesce(@approver, approved_by), "
            + "approved_at = CASE WHEN @approver::uuid IS NOT NULL THEN now() ELSE approved_at END, "
            + "revoked_by = CASE WHEN @newState = 'revoked' THEN @actor ELSE revoked_by END, "
            + "revoked_at = CASE WHEN @newState = 'revoked' THEN clock_timestamp() ELSE revoked_at END, "
            + "revoked_reason = CASE WHEN @newState = 'revoked' THEN @reason ELSE revoked_reason END "
            + "WHERE tenant_id = @tenant AND id = @id AND row_version = @version",
            ct, P(new SqlParam("id", grant.Id), new SqlParam("version", grant.Version), new SqlParam("newState", state), SqlParam.Uuid("approver", approvedBy),
                new SqlParam("actor", scopes.Current.RequiredUser.Value), new SqlParam("reason", reason))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] GrantParams(IamGrant grant) => P(new SqlParam("id", grant.Id), new SqlParam("member", grant.MembershipId), new SqlParam("role", grant.RoleId),
        new SqlParam("policy", grant.RolePolicyVersion), new SqlParam("scopeType", grant.CompanyId is null ? "tenant" : "company"), SqlParam.Uuid("company", grant.CompanyId),
        SqlParam.Timestamp("from", grant.EffectiveFrom), SqlParam.Timestamp("to", grant.EffectiveTo), new SqlParam("state", grant.State),
        new SqlParam("sensitive", grant.RequiresApproval), new SqlParam("actor", grant.ProposedBy), new SqlParam("checksum", grant.Checksum), new SqlParam("reason", grant.Reason));
    private SqlParam[] P(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    private static SqlParam Strings(string name, IEnumerable<string> values) => new(name, values.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Text);
    private static IamRole Role(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt64(3), r.GetInt64(4), r.GetInt64(5), r.GetString(6), r.GetFieldValue<string[]>(7));
    private static IamRoleChange Change(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetInt64(2), r.GetInt64(3), r.GetString(4), r.GetFieldValue<string[]>(5), r.GetBoolean(6), r.GetString(7), r.GetGuid(8), r.GetString(9), r.GetString(10));
    private static IamMember Member(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetFieldValue<DateTimeOffset>(4), r.GetNullableTimestamp(5), r.GetInt64(6), r.GetString(7));
    private static IamGrant Grant(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetGuid(3), r.GetInt64(4), r.GetNullableGuid(5),
        r.GetFieldValue<DateTimeOffset>(6), r.GetNullableTimestamp(7), r.GetString(8), r.GetInt64(9), r.GetBoolean(10), r.GetGuid(11), r.GetNullableGuid(12), r.GetString(13), r.GetString(14),
        new IamGrantDisplay(r.GetString(15), r.GetString(16), r.GetString(17), r.GetNullableString(18), r.GetNullableString(19), r.GetInt64(20), r.GetNullableGuid(21), r.GetNullableTimestamp(22), r.GetNullableString(23)));
}
