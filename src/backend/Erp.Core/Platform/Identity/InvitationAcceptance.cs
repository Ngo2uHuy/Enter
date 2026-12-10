using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Platform.Identity;

[Capability("IAM-02")]
[Capability("IAM-03")]
[Capability("IAM-06")]
[Capability("FND-05")]
public sealed class InvitationAcceptance(IInvitationAcceptanceStore store, PermissionCatalog catalog, IClock clock, IIdGenerator ids)
{
    public async Task<InvitationPreview> PreviewAsync(AuthenticatedPrincipal principal, string token, string correlationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(principal);
        var hash = InvitationIntegrity.HashToken(InvitationIntegrity.NormalizeToken(token));
        return await store.PreviewAsync(principal, hash, correlationId, cancellationToken).ConfigureAwait(false)
            ?? throw new ErpException(PlatformErrors.NotFound("invitation"));
    }

    public Task<AcceptedInvitation> AcceptAsync(AuthenticatedPrincipal principal, string token, string correlationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(principal);
        if (!principal.EmailVerified || string.IsNullOrWhiteSpace(principal.Email))
            throw new ErpException(new ErpError("iam.invitation.verified_email_required", ErrorKind.Forbidden, "Cần email đã xác minh từ IdP."));
        var hash = InvitationIntegrity.HashToken(InvitationIntegrity.NormalizeToken(token));
        return store.AcceptAsync(principal, hash, correlationId, PlanAsync, cancellationToken);
    }

    private Task<InvitationAcceptPlan> PlanAsync(InvitationAcceptanceContext ctx, CancellationToken ct)
    {
        if (ctx.UserState != "active")
            throw new ErpException(new ErpError("iam.user.inactive", ErrorKind.Forbidden, "Tài khoản không hoạt động."));
        var inv = ctx.Invitation;
        if (inv.Status != "pending")
            throw new ErpException(new ErpError("iam.invitation.state_conflict", ErrorKind.Conflict, "Lời mời đã dùng hoặc đã thu hồi."));
        var now = IamIntegrity.Normalize(clock.UtcNow);
        if (inv.ExpiresAt <= now)
            throw new ErpException(new ErpError("iam.invitation.expired", ErrorKind.Conflict, "Lời mời đã hết hạn."));
        if (inv.InvitedBy == ctx.UserId)
            throw new ErpException(new ErpError("iam.invitation.self_accept", ErrorKind.Forbidden, "Không tự chấp nhận lời mời của chính mình."));
        IamIntegrity.Verify(inv.Checksum, InvitationIntegrity.InvitationHash(ctx.TenantId, inv));

        var email = string.IsNullOrWhiteSpace(ctx.VerifiedEmail) ? null : ctx.VerifiedEmail.Trim().ToLowerInvariant();
        if (email is null || !string.Equals(email, inv.RecipientEmail, StringComparison.Ordinal))
            throw new ErpException(new ErpError("iam.invitation.recipient_mismatch", ErrorKind.Forbidden, "Email không khớp người nhận lời mời."));
        if (inv.TargetUserId is { } target && target != ctx.UserId)
            throw new ErpException(new ErpError("iam.invitation.recipient_mismatch", ErrorKind.Forbidden, "Tài khoản không khớp lời mời khôi phục."));

        var (membershipId, isRecovery) = ResolveMembership(ctx);
        var from = inv.EffectiveFrom > now ? IamIntegrity.Normalize(inv.EffectiveFrom) : now;
        var to = inv.EffectiveTo is { } end ? IamIntegrity.Normalize(end) : (DateTimeOffset?)null;
        if (to <= from)
            throw new ErpException(new ErpError("iam.invitation.expired", ErrorKind.Conflict, "Hiệu lực membership của lời mời đã kết thúc."));

        var (grant, note) = BuildInitialGrant(ctx, membershipId, from, to);
        var reason = isRecovery ? "Recovered membership via tenant invitation" : "Accepted tenant invitation";
        return Task.FromResult(new InvitationAcceptPlan(membershipId, isRecovery, from, to, grant, note, reason));
    }

    private (Guid Id, bool Recovery) ResolveMembership(InvitationAcceptanceContext ctx)
    {
        if (ctx.ExistingMember is not { } existing) return (ids.NewId(), false);
        if (existing.State == "active")
            throw new ErpException(new ErpError("iam.invitation.member_active", ErrorKind.Conflict, "Bạn đã là thành viên đang hoạt động."));
        if (existing.State is not ("locked" or "ended" or "invited"))
            throw new ErpException(new ErpError("iam.invitation.state_conflict", ErrorKind.Conflict, "Trạng thái thành viên không hợp lệ."));
        return (existing.Id, existing.State is "locked" or "ended");
    }

    private (IamGrant? Grant, string? Note) BuildInitialGrant(InvitationAcceptanceContext ctx, Guid membershipId, DateTimeOffset from, DateTimeOffset? to)
    {
        var inv = ctx.Invitation;
        if (inv.InitialRoleId is not { } roleId) return (null, null);
        if (ctx.InitialRole is null || ctx.InitialRole.State != "active" || ctx.InitialRole.PolicyVersion != inv.InitialRolePolicyVersion)
            return (null, "skipped_policy_changed");
        if (inv.InitialCompanyId is not null && !ctx.InitialCompanyActive)
            return (null, "skipped_company_inactive");
        var set = ctx.InitialRole.Permissions.ToHashSet(StringComparer.Ordinal);
        if (catalog.SodRules.Any(rule => set.Contains(rule.First.Value) && set.Contains(rule.Second.Value)))
            return (null, "skipped_sod_conflict");
        var sensitive = ctx.InitialRole.Permissions.Any(key => IamIntegrity.IsSensitive(catalog.Get(new PermissionKey(key))));
        if (sensitive != inv.InitialRequiresApproval) return (null, "skipped_policy_changed");
        var draft = new IamGrant(ids.NewId(), membershipId, ctx.UserId, roleId, ctx.InitialRole.PolicyVersion,
            inv.InitialCompanyId, from, to, sensitive ? "pending_approval" : "active", 1, sensitive, inv.InvitedBy, null, "", inv.Reason);
        return (draft with { Checksum = IamIntegrity.GrantHash(ctx.TenantId, draft) }, sensitive ? "pending_independent_approval" : "activated");
    }
}
