using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;
using Erp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Erp.Infrastructure.Identity;

public sealed class InvitationAcceptanceStore(ErpDbContext db, ErpInfrastructureOptions options, ITransactionRunner transactions,
    IIamAdministrationStore iam, IExecutionScopeAccessor scopes, IIdGenerator ids, IClock clock, IAuditWriter audit, IOutboxWriter outbox) : IInvitationAcceptanceStore
{
    private sealed record ResolvedLookup(Guid TenantId, Guid InvitationId, Guid UserId, string UserState, string? VerifiedEmail);

    public async Task<InvitationPreview?> PreviewAsync(AuthenticatedPrincipal principal, string tokenHash, string correlationId, CancellationToken ct)
    {
        var resolved = await ResolveDirectoryAsync(principal, tokenHash, correlationId, false, ct).ConfigureAwait(false);
        if (resolved is null || resolved.UserState != "active") return null;
        var tenantScope = ExecutionScope.ForTenant(new TenantId(resolved.TenantId), new UserId(resolved.UserId), correlationId);
        using (db.UseBootstrapScope(tenantScope))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
            var tenantName = await GetActiveTenantNameAsync(resolved.TenantId, ct).ConfigureAwait(false);
            var inv = await GetInvitationByHashAsync(resolved.TenantId, resolved.InvitationId, tokenHash, ct).ConfigureAwait(false);
            if (tenantName is null || inv is null) { await tx.CommitAsync(ct).ConfigureAwait(false); return null; }
            var emailMatches = resolved.VerifiedEmail is not null && string.Equals(resolved.VerifiedEmail, inv.RecipientEmail, StringComparison.Ordinal);
            var userMatches = inv.TargetUserId is null || inv.TargetUserId == resolved.UserId;
            if (!emailMatches || !userMatches) { await tx.CommitAsync(ct).ConfigureAwait(false); return null; }
            var member = await GetMemberByUserAsync(resolved.TenantId, resolved.UserId, ct).ConfigureAwait(false);
            await tx.CommitAsync(ct).ConfigureAwait(false);
            return new InvitationPreview(inv.Id, resolved.TenantId, tenantName, inv.RecipientEmail, true, inv.ExpiresAt, inv.Status,
                inv.Display?.InitialRoleCode, inv.Display?.InitialRoleName, inv.Display?.InitialCompanyCode, inv.Display?.InitialCompanyName,
                inv.InitialRequiresApproval, member is { State: "locked" or "ended" });
        }
    }

    public async Task<AcceptedInvitation> AcceptAsync(AuthenticatedPrincipal principal, string tokenHash, string correlationId,
        Func<InvitationAcceptanceContext, CancellationToken, Task<InvitationAcceptPlan>> planAcceptance, CancellationToken ct)
    {
        var resolved = await ResolveDirectoryAsync(principal, tokenHash, correlationId, true, ct).ConfigureAwait(false)
            ?? throw new ErpException(PlatformErrors.NotFound("invitation"));
        scopes.Set(ExecutionScope.ForTenant(new TenantId(resolved.TenantId), new UserId(resolved.UserId), correlationId));
        return await transactions.ExecuteAsync(async txCt =>
        {
            await iam.LockPolicyAsync(txCt).ConfigureAwait(false);
            var tenantName = await GetActiveTenantNameAsync(resolved.TenantId, txCt).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.NotFound("invitation"));
            var inv = await GetInvitationByHashAsync(resolved.TenantId, resolved.InvitationId, tokenHash, txCt).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.NotFound("invitation"));
            var member = await GetMemberByUserAsync(resolved.TenantId, resolved.UserId, txCt).ConfigureAwait(false);
            var role = inv.InitialRoleId is { } roleId ? await iam.GetRoleAsync(roleId, txCt).ConfigureAwait(false) : null;
            var companyActive = inv.InitialCompanyId is not { } companyId || await iam.CompanyExistsAsync(companyId, txCt).ConfigureAwait(false);
            var plan = await planAcceptance(new(resolved.TenantId, resolved.UserId, resolved.UserState,
                resolved.VerifiedEmail, tenantName, inv, member, role, companyActive), txCt).ConfigureAwait(false);
            await ApplyAcceptanceAsync(resolved, tokenHash, inv, member, plan, txCt).ConfigureAwait(false);
            return new AcceptedInvitation(resolved.TenantId, tenantName, plan.MembershipId, "active", plan.IsRecovery,
                plan.InitialGrant?.Id, plan.InitialGrant?.State, plan.InitialGrantNote);
        }, ct).ConfigureAwait(false);
    }

    private Task<string?> GetActiveTenantNameAsync(Guid tenantId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT t.name FROM platform.tenant t JOIN platform.tenant_placement p ON p.tenant_id = t.id "
            + "WHERE t.id = @tenant AND t.state = 'active' AND p.cell_id = @cell AND p.state = 'active'",
            r => r.GetString(0), ct, new SqlParam("tenant", tenantId), new SqlParam("cell", options.CellId));

    private async Task ApplyAcceptanceAsync(ResolvedLookup resolved, string tokenHash, IamInvitation inv, IamMember? member, InvitationAcceptPlan plan, CancellationToken ct)
    {
        var now = IamIntegrity.Normalize(clock.UtcNow);
        if (member is null)
        {
            await db.ExecuteAsync("INSERT INTO identity.membership (tenant_id, id, user_id, state, effective_from, effective_to) VALUES (@tenant, @id, @user, 'invited', @from, @to)",
                ct, new SqlParam("tenant", resolved.TenantId), new SqlParam("id", plan.MembershipId), new SqlParam("user", resolved.UserId),
                SqlParam.Timestamp("from", plan.EffectiveFrom), SqlParam.Timestamp("to", plan.EffectiveTo)).ConfigureAwait(false);
        }
        var accepted = await db.ExecuteAsync(
            "UPDATE identity.invitation SET status = 'accepted', accepted_by = @user, accepted_at = @at, membership_id = @member "
            + "WHERE tenant_id = @tenant AND id = @id AND status = 'pending' AND row_version = @version",
            ct, new SqlParam("tenant", resolved.TenantId), new SqlParam("id", inv.Id), new SqlParam("version", inv.Version),
            new SqlParam("user", resolved.UserId), SqlParam.Timestamp("at", now), new SqlParam("member", plan.MembershipId)).ConfigureAwait(false);
        if (accepted != 1) throw new ErpException(new ErpError("iam.invitation.state_conflict", ErrorKind.Conflict, "Lời mời đã dùng hoặc thu hồi."));
        await db.ExecuteAsync("UPDATE identity.invitation_directory SET state = 'consumed' WHERE token_hash = @hash AND tenant_id = @tenant AND invitation_id = @id AND state = 'pending'",
            ct, new SqlParam("hash", tokenHash), new SqlParam("tenant", resolved.TenantId), new SqlParam("id", inv.Id)).ConfigureAwait(false);
        await db.ExecuteAsync(
            "UPDATE identity.membership SET state = 'active', effective_from = @from, effective_to = @to, last_invitation_id = @invId, "
            + "state_changed_by = @user, state_changed_at = @at, state_reason = @reason WHERE tenant_id = @tenant AND id = @member",
            ct, new SqlParam("tenant", resolved.TenantId), new SqlParam("member", plan.MembershipId), SqlParam.Timestamp("from", plan.EffectiveFrom),
            SqlParam.Timestamp("to", plan.EffectiveTo), new SqlParam("invId", inv.Id), new SqlParam("user", resolved.UserId),
            SqlParam.Timestamp("at", now), new SqlParam("reason", plan.Reason)).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO identity.membership_directory (user_id, tenant_id, state, updated_at) VALUES (@user, @tenant, 'active', @at) "
            + "ON CONFLICT (user_id, tenant_id) DO UPDATE SET state = 'active', updated_at = @at",
            ct, new SqlParam("user", resolved.UserId), new SqlParam("tenant", resolved.TenantId), SqlParam.Timestamp("at", now)).ConfigureAwait(false);
        if (plan.InitialGrant is { } grant) await iam.InsertGrantAsync(grant, ct).ConfigureAwait(false);
        var action = plan.IsRecovery ? "iam.membership.recovered" : "iam.membership.activated";
        await audit.WriteAsync(new AuditEntry(action, "iam.membership", plan.MembershipId, "IAM-02", plan.Reason,
            Before: member is null ? null : JsonSerializer.SerializeToElement(new { member.State, member.Version }),
            After: JsonSerializer.SerializeToElement(new { membershipId = plan.MembershipId, invitationId = inv.Id, state = "active", recovered = plan.IsRecovery, initialGrantId = plan.InitialGrant?.Id, initialGrantState = plan.InitialGrant?.State, initialGrantNote = plan.InitialGrantNote })), ct).ConfigureAwait(false);
        await outbox.AppendAsync(new IntegrationEvent("iam.permissions_changed", 1, null, "iam.authority", plan.MembershipId, (member?.Version ?? 0) + 1,
            JsonSerializer.SerializeToElement(new { resourceId = plan.MembershipId, version = (member?.Version ?? 0) + 1, action })), ct).ConfigureAwait(false);
    }

    private Task<IamInvitation?> GetInvitationByHashAsync(Guid tenantId, Guid invitationId, string tokenHash, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT " + InvitationStore.SelectColumns + InvitationStore.SelectFrom
            + "WHERE i.tenant_id = @tenant AND i.id = @id AND i.token_hash = @hash",
            InvitationStore.ReadInvitation, ct, new SqlParam("tenant", tenantId), new SqlParam("id", invitationId), new SqlParam("hash", tokenHash));

    private async Task<ResolvedLookup?> ResolveDirectoryAsync(AuthenticatedPrincipal principal, string tokenHash, string correlationId, bool ensureUser, CancellationToken ct)
    {
        var verifiedEmail = principal.EmailVerified && !string.IsNullOrWhiteSpace(principal.Email) ? principal.Email.Trim().ToLowerInvariant() : null;
        using (db.UseBootstrapScope(ExecutionScope.ForCell(options.CellId, "bff", correlationId)))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
            (Guid Id, string State)? user = ensureUser
                ? await db.QuerySingleOrDefaultAsync<(Guid, string)?>(
                    "INSERT INTO identity.user_account (id, issuer, subject, display_name, email) VALUES (@id, @issuer, @subject, @name, @email) "
                    + "ON CONFLICT (issuer, subject) DO UPDATE SET display_name = EXCLUDED.display_name, email = coalesce(EXCLUDED.email, identity.user_account.email), updated_at = now() RETURNING id, state",
                    r => ((Guid, string)?)(r.GetGuid(0), r.GetString(1)), ct, new SqlParam("id", ids.NewId()), new SqlParam("issuer", principal.Issuer),
                    new SqlParam("subject", principal.Subject), new SqlParam("name", string.IsNullOrWhiteSpace(principal.DisplayName) ? principal.Subject : principal.DisplayName), SqlParam.Text("email", verifiedEmail)).ConfigureAwait(false)
                : await db.QuerySingleOrDefaultAsync<(Guid, string)?>(
                    "SELECT id, state FROM identity.user_account WHERE issuer = @issuer AND subject = @subject",
                    r => ((Guid, string)?)(r.GetGuid(0), r.GetString(1)), ct, new SqlParam("issuer", principal.Issuer), new SqlParam("subject", principal.Subject)).ConfigureAwait(false);
            var dir = await db.QuerySingleOrDefaultAsync<(Guid TenantId, Guid InvitationId)?>(
                "SELECT tenant_id, invitation_id FROM identity.invitation_directory WHERE token_hash = @hash AND cell_id = @cell",
                r => ((Guid, Guid)?)(r.GetGuid(0), r.GetGuid(1)), ct, new SqlParam("hash", tokenHash), new SqlParam("cell", options.CellId)).ConfigureAwait(false);
            await tx.CommitAsync(ct).ConfigureAwait(false);
            return user is null || dir is null ? null : new ResolvedLookup(dir.Value.TenantId, dir.Value.InvitationId, user.Value.Id, user.Value.State, verifiedEmail);
        }
    }

    private Task<IamMember?> GetMemberByUserAsync(Guid tenantId, Guid userId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT m.id, m.user_id, u.display_name, m.state, m.effective_from, m.effective_to, m.row_version, u.state "
            + "FROM identity.membership m JOIN identity.user_account u ON u.id = m.user_id "
            + "WHERE m.tenant_id = @tenant AND m.user_id = @user",
            InvitationStore.ReadMember, ct, new SqlParam("tenant", tenantId), new SqlParam("user", userId));
}
