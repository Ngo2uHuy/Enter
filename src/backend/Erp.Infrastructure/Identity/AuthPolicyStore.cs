using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Identity;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Identity;

public sealed class AuthPolicyStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IAuthPolicyStore
{
    private const string ChangeCols = "id, revision, base_policy_version, require_mfa_admin_finance, require_mfa_all_users, "
        + "step_up_max_age_minutes, session_idle_minutes, session_absolute_hours, requires_approval, status, proposed_by, approved_by, checksum, reason";

    public async Task<AuthPolicy> GetPolicyAsync(CancellationToken ct)
    {
        var found = await db.QuerySingleOrDefaultAsync(
            "SELECT require_mfa_admin_finance, require_mfa_all_users, step_up_max_age_minutes, session_idle_minutes, "
            + "session_absolute_hours, policy_version, last_revision, row_version FROM identity.auth_policy WHERE tenant_id = @tenant",
            ReadPolicy, ct, P()).ConfigureAwait(false);
        return found ?? AuthPolicy.Default;
    }

    public async Task<IReadOnlyList<AuthPolicyChange>> ListChangesAsync(long? beforeRevision, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT " + ChangeCols + " FROM identity.auth_policy_revision WHERE tenant_id = @tenant "
            + "AND (@before::bigint IS NULL OR revision < @before) ORDER BY revision DESC LIMIT @limit",
            ReadChange, ct, P(new SqlParam("before", beforeRevision, NpgsqlDbType.Bigint), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<AuthPolicyChange?> GetChangeAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT " + ChangeCols + " FROM identity.auth_policy_revision WHERE tenant_id = @tenant AND id = @id",
            ReadChange, ct, P(new SqlParam("id", id)));

    public async Task InsertChangeAsync(AuthPolicy current, AuthPolicyChange change, CancellationToken ct)
    {
        await db.ExecuteAsync("INSERT INTO identity.auth_policy (tenant_id) VALUES (@tenant) ON CONFLICT (tenant_id) DO NOTHING", ct, P()).ConfigureAwait(false);
        await db.ExecuteAsync("UPDATE identity.auth_policy_revision SET status = 'superseded' WHERE tenant_id = @tenant AND status = 'pending_approval'", ct, P()).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO identity.auth_policy_revision (tenant_id, id, revision, base_policy_version, require_mfa_admin_finance, "
            + "require_mfa_all_users, step_up_max_age_minutes, session_idle_minutes, session_absolute_hours, requires_approval, status, proposed_by, checksum, reason) "
            + "VALUES (@tenant, @id, @rev, @base, @mfaAdmin, @mfaAll, @stepUp, @idle, @abs, @reqApp, @status, @actor, @checksum, @reason)",
            ct, P(new SqlParam("id", change.Id), new SqlParam("rev", change.Revision), new SqlParam("base", change.BasePolicyVersion),
                new SqlParam("mfaAdmin", change.RequireMfaAdminFinance), new SqlParam("mfaAll", change.RequireMfaAllUsers),
                new SqlParam("stepUp", (long)change.StepUpMaxAgeMinutes), new SqlParam("idle", (long)change.SessionIdleMinutes),
                new SqlParam("abs", (long)change.SessionAbsoluteHours), new SqlParam("reqApp", change.RequiresApproval),
                new SqlParam("status", change.Status), new SqlParam("actor", change.ProposedBy),
                new SqlParam("checksum", change.Checksum), new SqlParam("reason", change.Reason))).ConfigureAwait(false);
        var updated = await db.ExecuteAsync(
            "UPDATE identity.auth_policy SET last_revision = @rev, row_version = row_version + 1, updated_at = clock_timestamp() "
            + "WHERE tenant_id = @tenant AND row_version = @ver AND policy_version = @base AND greatest(last_revision, policy_version) + 1 = @rev",
            ct, P(new SqlParam("rev", change.Revision), new SqlParam("ver", current.Version), new SqlParam("base", change.BasePolicyVersion))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task ApplyChangeAsync(AuthPolicy current, AuthPolicyChange change, CancellationToken ct)
    {
        await db.ExecuteAsync("UPDATE identity.auth_policy_revision SET status = 'superseded' WHERE tenant_id = @tenant AND id <> @id AND status = 'active'",
            ct, P(new SqlParam("id", change.Id))).ConfigureAwait(false);
        if (change.RequiresApproval)
        {
            await db.ExecuteAsync("UPDATE identity.auth_policy_revision SET status = 'active', approved_by = @actor, approved_at = clock_timestamp() "
                + "WHERE tenant_id = @tenant AND id = @id AND status = 'pending_approval'",
                ct, P(new SqlParam("id", change.Id), new SqlParam("actor", scopes.Current.RequiredUser.Value))).ConfigureAwait(false);
        }
        var updated = await db.ExecuteAsync(
            "UPDATE identity.auth_policy SET require_mfa_admin_finance = @mfaAdmin, require_mfa_all_users = @mfaAll, "
            + "step_up_max_age_minutes = @stepUp, session_idle_minutes = @idle, session_absolute_hours = @abs, "
            + "policy_version = @rev, row_version = row_version + 1, updated_at = clock_timestamp() "
            + "WHERE tenant_id = @tenant AND policy_version = @base AND last_revision = @rev",
            ct, P(new SqlParam("mfaAdmin", change.RequireMfaAdminFinance), new SqlParam("mfaAll", change.RequireMfaAllUsers),
                new SqlParam("stepUp", (long)change.StepUpMaxAgeMinutes), new SqlParam("idle", (long)change.SessionIdleMinutes),
                new SqlParam("abs", (long)change.SessionAbsoluteHours), new SqlParam("rev", change.Revision), new SqlParam("base", change.BasePolicyVersion))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] P(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    private static AuthPolicy ReadPolicy(DbDataReader r) => new(r.GetBoolean(0), r.GetBoolean(1), (int)r.GetInt64(2), (int)r.GetInt64(3), (int)r.GetInt64(4), r.GetInt64(5), r.GetInt64(6), r.GetInt64(7));
    private static AuthPolicyChange ReadChange(DbDataReader r) => new(r.GetGuid(0), r.GetInt64(1), r.GetInt64(2), r.GetBoolean(3), r.GetBoolean(4), (int)r.GetInt64(5), (int)r.GetInt64(6), (int)r.GetInt64(7), r.GetBoolean(8), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetString(12), r.GetString(13));
}
