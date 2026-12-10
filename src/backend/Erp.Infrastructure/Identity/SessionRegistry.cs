using System.Security.Cryptography;
using System.Text;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Identity;
using Erp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Erp.Infrastructure.Identity;

[Capability("IAM-01")]
public sealed class SessionRegistry(ErpDbContext db, ErpInfrastructureOptions options, IIdGenerator ids, IClock clock) : ISessionRegistry
{
    public async Task<IssuedSession> RegisterAsync(AuthenticatedPrincipal principal, SessionLifetime lifetime, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(principal);
        lifetime.Validate();
        using var scope = Bootstrap();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var verifiedEmail = principal.EmailVerified && !string.IsNullOrWhiteSpace(principal.Email) ? principal.Email.Trim().ToLowerInvariant() : null;
        var userId = await db.QuerySingleOrDefaultAsync(
            "INSERT INTO identity.user_account (id, issuer, subject, display_name, email) VALUES (@id, @issuer, @subject, @name, @email) "
            + "ON CONFLICT (issuer, subject) DO UPDATE SET display_name = EXCLUDED.display_name, email = coalesce(EXCLUDED.email, identity.user_account.email), updated_at = now() "
            + "WHERE identity.user_account.state = 'active' RETURNING id", r => r.GetGuid(0), cancellationToken,
            new SqlParam("id", ids.NewId()), new SqlParam("issuer", principal.Issuer), new SqlParam("subject", principal.Subject),
            new SqlParam("name", string.IsNullOrWhiteSpace(principal.DisplayName) ? principal.Subject : principal.DisplayName),
            SqlParam.Text("email", verifiedEmail)).ConfigureAwait(false);
        if (userId == Guid.Empty) throw SessionErrors.Required();
        var secret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var sessionId = ids.NewId();
        var now = IamIntegrity.Normalize(clock.UtcNow);
        var absolute = now.AddHours(lifetime.AbsoluteHours);
        var authTime = principal.AuthTime is { } at ? IamIntegrity.Normalize(at) : now;
        DateTimeOffset? mfaAt = principal.MfaVerified ? authTime : null;
        await db.ExecuteAsync("INSERT INTO identity.auth_session (id, user_id, cell_id, secret_hash, created_at, last_seen_at, idle_minutes, idle_expires_at, absolute_expires_at, idp_sid, auth_time, mfa_verified, mfa_verified_at) "
            + "VALUES (@id, @user, @cell, @hash, @at, @at, @idle, @idleExpires, @absolute, @idpSid, @authTime, @mfa, @mfaAt)", cancellationToken,
            new SqlParam("id", sessionId), new SqlParam("user", userId), new SqlParam("cell", options.CellId), new SqlParam("hash", Hash(secret)),
            SqlParam.Timestamp("at", now), new SqlParam("idle", (long)lifetime.IdleMinutes), SqlParam.Timestamp("idleExpires", now.AddMinutes(lifetime.IdleMinutes)),
            SqlParam.Timestamp("absolute", absolute), SqlParam.Text("idpSid", principal.IdpSessionId), SqlParam.Timestamp("authTime", authTime),
            new SqlParam("mfa", principal.MfaVerified), SqlParam.Timestamp("mfaAt", mfaAt)).ConfigureAwait(false);
        await WriteSecurityEventAsync(sessionId, userId, "issued", cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new IssuedSession(sessionId, secret, absolute);
    }

    public async Task<bool> ValidateAsync(AuthenticatedPrincipal principal, string secret, bool touch, CancellationToken cancellationToken)
    {
        if (principal.SessionId is null || !ValidSecret(secret)) return false;
        using var scope = Bootstrap();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        const string where = "s.id = @id AND s.cell_id = @cell AND s.secret_hash = @hash AND s.revoked_at IS NULL "
            + "AND s.idle_expires_at > clock_timestamp() AND s.absolute_expires_at > clock_timestamp() "
            + "AND EXISTS (SELECT 1 FROM identity.user_account u WHERE u.id = s.user_id AND u.issuer = @issuer AND u.subject = @subject AND u.state = 'active')";
        var id = touch
            ? await db.QuerySingleOrDefaultAsync("UPDATE identity.auth_session s SET last_seen_at = clock_timestamp(), idle_expires_at = least(absolute_expires_at, clock_timestamp() + idle_minutes * interval '1 minute') WHERE " + where + " RETURNING id",
                r => r.GetGuid(0), cancellationToken, AuthenticationParams(principal, secret)).ConfigureAwait(false)
            : await db.QuerySingleOrDefaultAsync("SELECT s.id FROM identity.auth_session s WHERE " + where,
                r => r.GetGuid(0), cancellationToken, AuthenticationParams(principal, secret)).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return id != Guid.Empty;
    }

    public async Task RevokeCurrentAsync(AuthenticatedPrincipal principal, string secret, CancellationToken cancellationToken)
    {
        if (principal.SessionId is null || !ValidSecret(secret)) throw SessionErrors.Required();
        using var scope = Bootstrap();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var userId = await db.QuerySingleOrDefaultAsync("UPDATE identity.auth_session s SET revoked_at = clock_timestamp(), revoked_reason = 'logout' "
            + "WHERE s.id = @id AND s.cell_id = @cell AND s.secret_hash = @hash AND s.revoked_at IS NULL "
            + "AND EXISTS (SELECT 1 FROM identity.user_account u WHERE u.id = s.user_id AND u.issuer = @issuer AND u.subject = @subject) RETURNING user_id",
            r => r.GetGuid(0), cancellationToken, AuthenticationParams(principal, secret)).ConfigureAwait(false);
        if (userId != Guid.Empty) await WriteSecurityEventAsync(principal.SessionId.Value, userId, "logout", cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> RecordStepUpAsync(AuthenticatedPrincipal principal, string secret, CancellationToken cancellationToken)
    {
        if (principal.SessionId is null || !ValidSecret(secret) || !principal.MfaVerified) return false;
        using var scope = Bootstrap();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var verifiedAt = IamIntegrity.Normalize(principal.AuthTime ?? clock.UtcNow);
        var userId = await db.QuerySingleOrDefaultAsync(
            "UPDATE identity.auth_session s SET mfa_verified = true, mfa_verified_at = greatest(coalesce(s.mfa_verified_at, @at), @at), "
            + "auth_time = greatest(coalesce(s.auth_time, @at), @at), last_seen_at = greatest(s.last_seen_at, clock_timestamp()) "
            + "WHERE s.id = @id AND s.cell_id = @cell AND s.secret_hash = @hash AND s.revoked_at IS NULL "
            + "AND s.idle_expires_at > clock_timestamp() AND s.absolute_expires_at > clock_timestamp() "
            + "AND EXISTS (SELECT 1 FROM identity.user_account u WHERE u.id = s.user_id AND u.issuer = @issuer AND u.subject = @subject AND u.state = 'active') RETURNING user_id",
            r => r.GetGuid(0), cancellationToken, [.. AuthenticationParams(principal, secret), SqlParam.Timestamp("at", verifiedAt)]).ConfigureAwait(false);
        if (userId != Guid.Empty)
        {
            await db.ExecuteAsync("INSERT INTO identity.auth_security_event (id, cell_id, session_id, user_id, event_type, affected_sessions) VALUES (@id, @cell, @session, @user, 'step_up_verified', 1)",
                cancellationToken, new SqlParam("id", ids.NewId()), new SqlParam("cell", options.CellId), new SqlParam("session", principal.SessionId.Value), new SqlParam("user", userId)).ConfigureAwait(false);
        }
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return userId != Guid.Empty;
    }

    public async Task<BackchannelLogoutResult> RevokeFromBackchannelAsync(BackchannelLogoutCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        using var scope = Bootstrap();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var claimed = await db.ExecuteAsync(
            "INSERT INTO identity.backchannel_logout_jti (issuer, jti, cell_id, expires_at) VALUES (@issuer, @jti, @cell, @exp) ON CONFLICT (issuer, jti) DO NOTHING",
            cancellationToken, new SqlParam("issuer", command.Issuer), new SqlParam("jti", command.Jti),
            new SqlParam("cell", options.CellId), SqlParam.Timestamp("exp", IamIntegrity.Normalize(command.ExpiresAt))).ConfigureAwait(false);
        if (claimed != 1)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new BackchannelLogoutResult(true, 0);
        }
        int revoked;
        if (!string.IsNullOrWhiteSpace(command.IdpSessionId) && !string.IsNullOrWhiteSpace(command.Subject))
        {
            revoked = await db.ExecuteAsync(
                "UPDATE identity.auth_session s SET revoked_at = clock_timestamp(), revoked_reason = 'idp_backchannel_logout' "
                + "FROM identity.user_account u WHERE s.user_id = u.id AND s.cell_id = @cell AND s.idp_sid = @sid "
                + "AND u.issuer = @issuer AND u.subject = @sub AND s.revoked_at IS NULL",
                cancellationToken, new SqlParam("cell", options.CellId), new SqlParam("sid", command.IdpSessionId),
                new SqlParam("issuer", command.Issuer), new SqlParam("sub", command.Subject)).ConfigureAwait(false);
        }
        else if (!string.IsNullOrWhiteSpace(command.IdpSessionId))
        {
            revoked = await db.ExecuteAsync(
                "UPDATE identity.auth_session s SET revoked_at = clock_timestamp(), revoked_reason = 'idp_backchannel_logout' "
                + "FROM identity.user_account u WHERE s.user_id = u.id AND s.cell_id = @cell AND s.idp_sid = @sid "
                + "AND u.issuer = @issuer AND s.revoked_at IS NULL",
                cancellationToken, new SqlParam("cell", options.CellId), new SqlParam("sid", command.IdpSessionId),
                new SqlParam("issuer", command.Issuer)).ConfigureAwait(false);
        }
        else
        {
            revoked = await db.ExecuteAsync(
                "UPDATE identity.auth_session s SET revoked_at = clock_timestamp(), revoked_reason = 'idp_backchannel_logout' "
                + "FROM identity.user_account u WHERE s.user_id = u.id AND s.cell_id = @cell "
                + "AND u.issuer = @issuer AND u.subject = @sub AND s.revoked_at IS NULL",
                cancellationToken, new SqlParam("cell", options.CellId), new SqlParam("issuer", command.Issuer),
                new SqlParam("sub", command.Subject ?? string.Empty)).ConfigureAwait(false);
        }
        if (revoked > 0)
        {
            await db.ExecuteAsync("INSERT INTO identity.auth_security_event (id, cell_id, event_type, affected_sessions) VALUES (@id, @cell, 'idp_backchannel_logout', @count)",
                cancellationToken, new SqlParam("id", ids.NewId()), new SqlParam("cell", options.CellId), new SqlParam("count", (long)revoked)).ConfigureAwait(false);
        }
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new BackchannelLogoutResult(false, revoked);
    }

    public Task<SessionAuthState?> GetAuthStateAsync(Guid sessionId, Guid userId, CancellationToken cancellationToken)
        => db.QuerySingleOrDefaultAsync(
            "SELECT id, mfa_verified, mfa_verified_at, auth_time FROM identity.auth_session "
            + "WHERE id = @id AND user_id = @user AND cell_id = @cell AND revoked_at IS NULL "
            + "AND idle_expires_at > clock_timestamp() AND absolute_expires_at > clock_timestamp()",
            r => new SessionAuthState(r.GetGuid(0), r.GetBoolean(1), r.GetNullableTimestamp(2), r.GetNullableTimestamp(3)),
            cancellationToken, new SqlParam("id", sessionId), new SqlParam("user", userId), new SqlParam("cell", options.CellId));

    public async Task<bool> UseTenantAsync(AuthenticatedPrincipal principal, Guid tenantId, Guid userId, bool touch, CancellationToken cancellationToken)
    {
        if (principal.SessionId is not { } sessionId) return false;
        // Caller owns an explicit tenant transaction; missing context is denied by RLS and command guard.
        SqlParam[] parameters = [new("tenant", tenantId), new("session", sessionId), new("user", userId), new("cell", options.CellId),
            new("issuer", principal.Issuer), new("subject", principal.Subject)];
        const string valid = "s.id = @session AND s.user_id = @user AND s.cell_id = @cell AND s.revoked_at IS NULL "
            + "AND s.idle_expires_at > clock_timestamp() AND s.absolute_expires_at > clock_timestamp() "
            + "AND EXISTS (SELECT 1 FROM identity.user_account u WHERE u.id = @user AND u.issuer = @issuer AND u.subject = @subject AND u.state = 'active')";
        if (!touch)
            return await db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM identity.auth_session s WHERE " + valid
                + " AND NOT EXISTS (SELECT 1 FROM identity.session_tenant b WHERE b.tenant_id = @tenant AND b.session_id = s.id "
                + "AND (b.revoked_at IS NOT NULL OR b.idle_expires_at <= clock_timestamp() OR b.absolute_expires_at <= clock_timestamp())))",
                r => r.GetBoolean(0), cancellationToken, parameters).ConfigureAwait(false);

        await db.ExecuteAsync("INSERT INTO identity.session_tenant (tenant_id, id, session_id, user_id, membership_id, cell_id, created_at, last_seen_at, idle_minutes, idle_expires_at, absolute_expires_at) "
            + "SELECT @tenant, @binding, s.id, s.user_id, m.id, s.cell_id, clock_timestamp(), clock_timestamp(), s.idle_minutes, "
            + "least(s.idle_expires_at, clock_timestamp() + s.idle_minutes * interval '1 minute'), s.absolute_expires_at "
            + "FROM identity.auth_session s JOIN identity.membership m ON m.tenant_id = @tenant AND m.user_id = s.user_id AND m.state = 'active' WHERE " + valid
            + " ON CONFLICT (tenant_id, session_id) DO NOTHING", cancellationToken, [.. parameters, new SqlParam("binding", ids.NewId())]).ConfigureAwait(false);
        var changed = await db.ExecuteAsync("UPDATE identity.session_tenant b SET last_seen_at = clock_timestamp(), "
            + "idle_expires_at = least(b.absolute_expires_at, s.idle_expires_at, clock_timestamp() + b.idle_minutes * interval '1 minute') "
            + "FROM identity.auth_session s WHERE b.tenant_id = @tenant AND b.session_id = s.id AND b.user_id = @user "
            + "AND b.revoked_at IS NULL AND b.idle_expires_at > clock_timestamp() AND b.absolute_expires_at > clock_timestamp() AND " + valid,
            cancellationToken, parameters).ConfigureAwait(false);
        return changed == 1;
    }

    private IDisposable Bootstrap() => db.UseBootstrapScope(ExecutionScope.ForCell(options.CellId, "bff", ids.NewId().ToString("N")));
    private SqlParam[] AuthenticationParams(AuthenticatedPrincipal principal, string secret) => [new("id", principal.SessionId!.Value), new("cell", options.CellId),
        new("hash", Hash(secret)), new("issuer", principal.Issuer), new("subject", principal.Subject)];
    private Task WriteSecurityEventAsync(Guid sessionId, Guid userId, string type, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO identity.session_security_event (id, session_id, user_id, cell_id, event_type) VALUES (@id, @session, @user, @cell, @type)", ct,
            new SqlParam("id", ids.NewId()), new SqlParam("session", sessionId), new SqlParam("user", userId), new SqlParam("cell", options.CellId), new SqlParam("type", type));
    private static bool ValidSecret(string secret) => secret.Length == 64 && secret.All(char.IsAsciiHexDigit);
    private static string Hash(string secret) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
