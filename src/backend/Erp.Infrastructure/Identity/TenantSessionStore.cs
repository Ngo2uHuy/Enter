using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Identity;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Identity;

public sealed class TenantSessionStore(ErpDbContext db, IExecutionScopeAccessor scopes) : ITenantSessionStore
{
    private const string Select = "SELECT b.id, b.user_id, b.membership_id, u.display_name, b.created_at, b.last_seen_at, b.idle_expires_at, b.absolute_expires_at, "
        + "CASE WHEN b.revoked_at IS NOT NULL OR s.revoked_at IS NOT NULL THEN 'revoked' WHEN b.idle_expires_at <= clock_timestamp() OR b.absolute_expires_at <= clock_timestamp() THEN 'expired' ELSE 'active' END, "
        + "b.row_version, b.session_id = @current, coalesce(b.revoked_at, s.revoked_at), b.revoked_by, b.revoked_reason "
        + "FROM identity.session_tenant b JOIN identity.auth_session s ON s.id = b.session_id AND s.user_id = b.user_id AND s.cell_id = b.cell_id "
        + "JOIN identity.user_account u ON u.id = b.user_id WHERE b.tenant_id = @tenant ";
    public async Task<IReadOnlyList<TenantSession>> ListAsync(Guid? owner, Guid? after, int limit, Guid currentSessionId, CancellationToken ct)
        => await db.QueryAsync(Select + "AND (@owner::uuid IS NULL OR b.user_id = @owner) AND (@after::uuid IS NULL OR b.id > @after) ORDER BY b.id LIMIT @limit",
            Read, ct, P(currentSessionId, SqlParam.Uuid("owner", owner), SqlParam.Uuid("after", after), new SqlParam("limit", limit))).ConfigureAwait(false);
    public Task<TenantSession?> GetAsync(Guid id, Guid currentSessionId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(Select + "AND b.id = @id", Read, ct, P(currentSessionId, new SqlParam("id", id)));
    public async Task RevokeAsync(TenantSession session, string reason, CancellationToken ct)
    {
        var changed = await db.ExecuteAsync("UPDATE identity.session_tenant SET revoked_at = clock_timestamp(), revoked_by = @actor, revoked_reason = @reason "
            + "WHERE tenant_id = @tenant AND id = @id AND row_version = @version AND revoked_at IS NULL", ct,
            new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("id", session.Id), new SqlParam("version", session.Version),
            new SqlParam("actor", scopes.Current.RequiredUser.Value), new SqlParam("reason", reason)).ConfigureAwait(false);
        if (changed != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }
    private SqlParam[] P(Guid currentSessionId, params SqlParam[] parameters) => [new("tenant", scopes.Current.RequiredTenant.Value), new("current", currentSessionId), .. parameters];
    private static TenantSession Read(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), r.GetFieldValue<DateTimeOffset>(4),
        r.GetFieldValue<DateTimeOffset>(5), r.GetFieldValue<DateTimeOffset>(6), r.GetFieldValue<DateTimeOffset>(7), r.GetString(8), r.GetInt64(9), r.GetBoolean(10),
        r.GetNullableTimestamp(11), r.GetNullableGuid(12), r.GetNullableString(13));
}
