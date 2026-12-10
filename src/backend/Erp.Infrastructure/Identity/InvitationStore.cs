using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Identity;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Identity;

public sealed class InvitationStore(ErpDbContext db, ErpInfrastructureOptions options, IExecutionScopeAccessor scopes) : IInvitationStore
{
    internal const string SelectColumns =
        "i.id, i.recipient_email, i.recipient_display_name, i.target_user_id, i.initial_role_id, i.initial_role_policy_version, "
        + "i.initial_company_id, i.initial_requires_approval, i.effective_from, i.effective_to, i.expires_at, "
        + "CASE WHEN i.status = 'pending' AND i.expires_at <= clock_timestamp() THEN 'expired' ELSE i.status END, "
        + "i.invited_by, i.created_at, i.accepted_by, i.accepted_at, i.membership_id, i.revoked_by, i.revoked_at, i.revoked_reason, "
        + "i.row_version, i.checksum, i.reason, r.code, r.name, c.code, c.legal_name, tu.display_name, iu.display_name ";
    internal const string SelectFrom =
        "FROM identity.invitation i JOIN identity.user_account iu ON iu.id = i.invited_by "
        + "LEFT JOIN identity.user_account tu ON tu.id = i.target_user_id "
        + "LEFT JOIN identity.role r ON r.tenant_id = i.tenant_id AND r.id = i.initial_role_id "
        + "LEFT JOIN platform.company c ON c.tenant_id = i.tenant_id AND c.id = i.initial_company_id ";

    public async Task<IReadOnlyList<IamInvitation>> ListAsync(Guid? after, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT " + SelectColumns + SelectFrom
            + "WHERE i.tenant_id = @tenant AND (@after::uuid IS NULL OR i.id > @after) ORDER BY i.id LIMIT @limit",
            ReadInvitation, ct, P(SqlParam.Uuid("after", after), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<IamInvitation?> GetAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT " + SelectColumns + SelectFrom + "WHERE i.tenant_id = @tenant AND i.id = @id",
            ReadInvitation, ct, P(new SqlParam("id", id)));

    public async Task<bool> HasPendingForEmailAsync(string normalizedEmail, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync(
            "SELECT EXISTS (SELECT 1 FROM identity.invitation WHERE tenant_id = @tenant AND recipient_email = @email AND status = 'pending')",
            r => r.GetBoolean(0), ct, P(new SqlParam("email", normalizedEmail))).ConfigureAwait(false);

    public Task<IamMember?> FindMemberByEmailOrUserAsync(string normalizedEmail, Guid? userId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT m.id, m.user_id, u.display_name, m.state, m.effective_from, m.effective_to, m.row_version, u.state "
            + "FROM identity.membership m JOIN identity.user_account u ON u.id = m.user_id "
            + "WHERE m.tenant_id = @tenant AND ((@user::uuid IS NOT NULL AND m.user_id = @user) OR u.email = @email) LIMIT 1",
            ReadMember, ct, P(SqlParam.Uuid("user", userId), new SqlParam("email", normalizedEmail)));

    public Task<string?> GetUserEmailAsync(Guid userId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT email FROM identity.user_account WHERE id = @id",
            r => r.GetNullableString(0), ct, new SqlParam("id", userId));

    public async Task InsertAsync(IamInvitation invitation, string tokenHash, CancellationToken ct)
    {
        var scopeType = invitation.InitialRoleId is null ? null : (invitation.InitialCompanyId is null ? "tenant" : "company");
        await db.ExecuteAsync(
            "INSERT INTO identity.invitation (tenant_id, id, token_hash, recipient_email, recipient_display_name, target_user_id, "
            + "initial_role_id, initial_role_policy_version, initial_scope_type, initial_company_id, initial_requires_approval, "
            + "effective_from, effective_to, expires_at, status, invited_by, created_at, checksum, reason) "
            + "VALUES (@tenant, @id, @hash, @email, @name, @targetUser, @role, @roleVersion, @scopeType, @company, @sensitive, "
            + "@from, @to, @expires, 'pending', @invitedBy, @createdAt, @checksum, @reason)",
            ct, P(new SqlParam("id", invitation.Id), new SqlParam("hash", tokenHash), new SqlParam("email", invitation.RecipientEmail),
                SqlParam.Text("name", invitation.RecipientDisplayName), SqlParam.Uuid("targetUser", invitation.TargetUserId),
                SqlParam.Uuid("role", invitation.InitialRoleId), new SqlParam("roleVersion", invitation.InitialRolePolicyVersion, NpgsqlDbType.Bigint),
                SqlParam.Text("scopeType", scopeType), SqlParam.Uuid("company", invitation.InitialCompanyId),
                new SqlParam("sensitive", invitation.InitialRequiresApproval), SqlParam.Timestamp("from", invitation.EffectiveFrom),
                SqlParam.Timestamp("to", invitation.EffectiveTo), SqlParam.Timestamp("expires", invitation.ExpiresAt),
                new SqlParam("invitedBy", invitation.InvitedBy), SqlParam.Timestamp("createdAt", invitation.CreatedAt),
                new SqlParam("checksum", invitation.Checksum), new SqlParam("reason", invitation.Reason))).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO identity.invitation_directory (token_hash, tenant_id, invitation_id, cell_id, expires_at, state) "
            + "VALUES (@hash, @tenant, @id, @cell, @expires, 'pending')",
            ct, P(new SqlParam("hash", tokenHash), new SqlParam("id", invitation.Id), new SqlParam("cell", options.CellId),
                SqlParam.Timestamp("expires", invitation.ExpiresAt))).ConfigureAwait(false);
    }

    public async Task RevokeAsync(IamInvitation invitation, string reason, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync(
            "UPDATE identity.invitation SET status = 'revoked', revoked_by = @actor, revoked_at = clock_timestamp(), revoked_reason = @reason "
            + "WHERE tenant_id = @tenant AND id = @id AND row_version = @version AND status = 'pending'",
            ct, P(new SqlParam("id", invitation.Id), new SqlParam("version", invitation.Version),
                new SqlParam("actor", scopes.Current.RequiredUser.Value), new SqlParam("reason", reason))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
        await db.ExecuteAsync(
            "UPDATE identity.invitation_directory SET state = 'revoked' WHERE tenant_id = @tenant AND invitation_id = @id AND state = 'pending'",
            ct, P(new SqlParam("id", invitation.Id))).ConfigureAwait(false);
    }

    private SqlParam[] P(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    internal static IamMember ReadMember(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetFieldValue<DateTimeOffset>(4), r.GetNullableTimestamp(5), r.GetInt64(6), r.GetString(7));
    internal static IamInvitation ReadInvitation(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetNullableString(2), r.GetNullableGuid(3),
        r.GetNullableGuid(4), r.IsDBNull(5) ? null : r.GetInt64(5), r.GetNullableGuid(6), r.GetBoolean(7),
        r.GetFieldValue<DateTimeOffset>(8), r.GetNullableTimestamp(9), r.GetFieldValue<DateTimeOffset>(10), r.GetString(11),
        r.GetGuid(12), r.GetFieldValue<DateTimeOffset>(13), r.GetNullableGuid(14), r.GetNullableTimestamp(15), r.GetNullableGuid(16),
        r.GetNullableGuid(17), r.GetNullableTimestamp(18), r.GetNullableString(19), r.GetInt64(20), r.GetString(21), r.GetString(22),
        new InvitationDisplay(r.GetNullableString(23), r.GetNullableString(24), r.GetNullableString(25), r.GetNullableString(26), r.GetNullableString(27), r.GetNullableString(28)));
}
