using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Identity;

[Capability("IAM-02")]
[Capability("IAM-03")]
[Capability("IAM-06")]
public sealed class InvitationAdministration(ITransactionRunner transactions, IInvitationStore store,
    IIamAdministrationStore iam, IPermissionService permissions, PermissionCatalog catalog,
    IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit,
    IOutboxWriter outbox, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<IamInvitation>> ListAsync(Guid? after, int limit, CancellationToken cancellationToken)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit từ 1..100.");
        return transactions.ReadAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(IamPermissions.UserView, ct).ConfigureAwait(false);
            return await store.ListAsync(after, limit, ct).ConfigureAwait(false);
        }, cancellationToken);
    }

    public Task<IamInvitation> GetAsync(Guid id, CancellationToken cancellationToken)
        => transactions.ReadAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(IamPermissions.UserView, ct).ConfigureAwait(false);
            return await store.GetAsync(id, ct).ConfigureAwait(false) ?? throw Missing("invitation");
        }, cancellationToken);

    public Task<CreatedInvitation> CreateAsync(CreateInvitation command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var email = InvitationIntegrity.NormalizeEmail(command.RecipientEmail);
        var displayName = NormalizeOptionalName(command.RecipientDisplayName);
        ValidateText(command.Reason, "reason", 500);
        var expiryHours = command.ExpiresInHours ?? InvitationIntegrity.DefaultExpiryHours;
        if (expiryHours is < InvitationIntegrity.MinExpiryHours or > InvitationIntegrity.MaxExpiryHours)
            throw Invalid("expiresInHours", $"Thời hạn từ {InvitationIntegrity.MinExpiryHours}..{InvitationIntegrity.MaxExpiryHours} giờ.");
        if (command.InitialRoleId is null && (command.InitialRolePolicyVersion is not null || command.InitialCompanyId is not null))
            throw Invalid("initialRoleId", "Cần chọn vai trò khi chỉ định phiên bản hoặc công ty.");
        if (command.InitialRoleId is not null && command.InitialRolePolicyVersion is null)
            throw Invalid("initialRolePolicyVersion", "Cần phiên bản chính sách vai trò.");

        return MutateAsync(async ct =>
        {
            if (command.InitialRoleId is not null)
            {
                await permissions.RequireAsync(IamPermissions.GrantAssign, ct).ConfigureAwait(false);
                await permissions.RequireAsync(IamPermissions.GrantView, ct).ConfigureAwait(false);
            }
            if (idempotency.Replay is { } replay)
            {
                ReplayError(replay);
                if (replay.ResourceType != "iam.invitation" || replay.ResourceId is not { } replayId) throw Conflict();
                var existing = await store.GetAsync(replayId, ct).ConfigureAwait(false) ?? throw Missing("invitation");
                if (existing.Status != "revoked") IamIntegrity.Verify(existing.Checksum, InvitationIntegrity.InvitationHash(Tenant, existing));
                return new CreatedInvitation(existing, null, null);
            }
            var now = IamIntegrity.Normalize(clock.UtcNow);
            if (command.EffectiveFrom is { } requestedFrom && requestedFrom < now) throw Invalid("effectiveFrom", "Không cấp hiệu lực hồi tố.");
            var from = IamIntegrity.Normalize(command.EffectiveFrom ?? now);
            var to = command.EffectiveTo is { } end ? IamIntegrity.Normalize(end) : (DateTimeOffset?)null;
            if (to <= from) throw Invalid("effectiveTo", "Thời điểm kết thúc phải sau thời điểm bắt đầu.");
            var expiresAt = IamIntegrity.Normalize(now.AddHours(expiryHours));
            if (to <= expiresAt) throw Invalid("effectiveTo", "Hiệu lực phải sau thời điểm hết hạn lời mời.");

            var targetUserId = await ResolveTargetUserAsync(command, email, ct).ConfigureAwait(false);
            if (await store.HasPendingForEmailAsync(email, ct).ConfigureAwait(false))
                throw new ErpException(new ErpError("iam.invitation.duplicate", ErrorKind.Conflict, "Đã có lời mời chờ xử lý cho email này."));

            var requiresApproval = await ValidateInitialRoleAsync(command, targetUserId, from, to, ct).ConfigureAwait(false);
            var token = InvitationIntegrity.GenerateToken();
            var invitation = new IamInvitation(ids.NewId(), email, displayName, targetUserId, command.InitialRoleId,
                command.InitialRolePolicyVersion, command.InitialCompanyId, requiresApproval, from, to, expiresAt,
                "pending", Actor, now, null, null, null, null, null, null, 1, "", command.Reason.Trim());
            invitation = invitation with { Checksum = InvitationIntegrity.InvitationHash(Tenant, invitation) };
            await store.InsertAsync(invitation, InvitationIntegrity.HashToken(token), ct).ConfigureAwait(false);
            var saved = await store.GetAsync(invitation.Id, ct).ConfigureAwait(false) ?? invitation;
            await RecordAsync("invitation.created", saved.Id, saved.Version, Snapshot(saved), command.Reason, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "iam.invitation", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return new CreatedInvitation(saved, token, $"/invitations/accept?token={token}");
        }, cancellationToken);
    }

    public Task<IamInvitation> RevokeAsync(RevokeInvitation command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateText(command.Reason, "reason", 500);
        return MutateAsync(async ct =>
        {
            if (idempotency.Replay is { } replay)
            {
                ReplayError(replay);
                if (replay.ResourceType != "iam.invitation" || replay.ResourceId != command.Id) throw Conflict();
                return await store.GetAsync(command.Id, ct).ConfigureAwait(false) ?? throw Missing("invitation");
            }
            var invitation = await store.GetAsync(command.Id, ct).ConfigureAwait(false) ?? throw Missing("invitation");
            if (invitation.Version != command.Version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (invitation.Status is not ("pending" or "expired")) throw Conflict();
            IamIntegrity.Verify(invitation.Checksum, command.Checksum);
            var before = Snapshot(invitation);
            await store.RevokeAsync(invitation, command.Reason.Trim(), ct).ConfigureAwait(false);
            var current = await store.GetAsync(command.Id, ct).ConfigureAwait(false) ?? throw Missing("invitation");
            await RecordAsync("invitation.revoked", current.Id, current.Version, Snapshot(current), command.Reason, ct, before).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "iam.invitation", current.Id, current.Version, null, null, null, null), ct).ConfigureAwait(false);
            return current;
        }, cancellationToken);
    }

    private async Task<Guid?> ResolveTargetUserAsync(CreateInvitation command, string email, CancellationToken ct)
    {
        if (command.TargetMembershipId is { } targetMemberId)
        {
            if (command.TargetMembershipVersion is null) throw new ErpException(PlatformErrors.VersionRequired());
            var member = await iam.GetMemberAsync(targetMemberId, ct).ConfigureAwait(false) ?? throw Missing("membership");
            if (member.Version != command.TargetMembershipVersion.Value) throw new ErpException(PlatformErrors.VersionMismatch());
            if (member.UserId == Actor) throw new ErpException(new ErpError("iam.invitation.self_invite", ErrorKind.Forbidden, "Không tự mời hoặc khôi phục chính mình."));
            if (member.UserState != "active" || member.State is not ("locked" or "ended")) throw Conflict();
            var storedEmail = await store.GetUserEmailAsync(member.UserId, ct).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(storedEmail) && !string.Equals(storedEmail, email, StringComparison.Ordinal))
                throw Invalid("recipientEmail", "Email khôi phục phải khớp email đã xác minh của tài khoản.");
            return member.UserId;
        }
        var callerEmail = await store.GetUserEmailAsync(Actor, ct).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(callerEmail) && string.Equals(callerEmail, email, StringComparison.Ordinal))
            throw new ErpException(new ErpError("iam.invitation.self_invite", ErrorKind.Forbidden, "Không tự mời chính mình."));
        var existingMember = await store.FindMemberByEmailOrUserAsync(email, null, ct).ConfigureAwait(false);
        if (existingMember is { State: "active" })
            throw new ErpException(new ErpError("iam.invitation.member_active", ErrorKind.Conflict, "Người dùng đã là thành viên đang hoạt động."));
        if (existingMember is { State: "locked" or "ended" })
            throw new ErpException(new ErpError("iam.invitation.recovery_required", ErrorKind.Conflict, "Người dùng từng là thành viên đã khóa/kết thúc; dùng quy trình mời khôi phục."));
        return null;
    }

    private async Task<bool> ValidateInitialRoleAsync(CreateInvitation command, Guid? targetUserId, DateTimeOffset from, DateTimeOffset? to, CancellationToken ct)
    {
        if (command.InitialRoleId is not { } roleId) return false;
        var role = await iam.GetRoleAsync(roleId, ct).ConfigureAwait(false) ?? throw Missing("role");
        if (role.PolicyVersion != command.InitialRolePolicyVersion!.Value) throw new ErpException(PlatformErrors.VersionMismatch());
        if (role.State != "active" || role.PolicyVersion == 0) throw Conflict();
        if (command.InitialCompanyId is { } companyId && !await iam.CompanyExistsAsync(companyId, ct).ConfigureAwait(false))
            throw Missing("company");
        EnsureSod(role.Permissions);
        if (command.TargetMembershipId is { } memberId && targetUserId is { } uid)
        {
            var probe = new IamGrant(Guid.Empty, memberId, uid, role.Id, role.PolicyVersion, command.InitialCompanyId,
                from, to, "active", 1, false, Actor, null, "", command.Reason.Trim());
            var conflicts = await iam.FindConflictsAsync(null, role.Permissions, probe, catalog.SodRules, ct).ConfigureAwait(false);
            if (conflicts.Count != 0) throw SodConflict();
        }
        return role.Permissions.Any(key => IamIntegrity.IsSensitive(catalog.Get(new PermissionKey(key))));
    }

    private Guid Tenant => scopes.Current.RequiredTenant.Value;
    private Guid Actor => scopes.Current.RequiredUser.Value;
    private void RequireTenantScope()
    {
        if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null)
            throw new ErpException(PlatformErrors.Forbidden("iam.tenant_scope"));
        _ = Actor; _ = Tenant;
    }
    private Task<T> MutateAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await iam.LockPolicyAsync(ct).ConfigureAwait(false);
            await permissions.RequireAsync(IamPermissions.UserInvite, ct).ConfigureAwait(false);
            await permissions.RequireAsync(IamPermissions.UserView, ct).ConfigureAwait(false);
            return await work(ct).ConfigureAwait(false);
        }, cancellationToken);
    private void EnsureSod(IReadOnlyList<string> rolePermissions)
    {
        var set = rolePermissions.ToHashSet(StringComparer.Ordinal);
        if (catalog.SodRules.Any(rule => set.Contains(rule.First.Value) && set.Contains(rule.Second.Value)))
            throw SodConflict();
    }
    private async Task RecordAsync(string action, Guid id, long version, object snapshot, string reason, CancellationToken ct, object? before = null)
    {
        await audit.WriteAsync(new AuditEntry("iam." + action, "iam.invitation", id, "IAM-02", reason.Trim(),
            Before: before is null ? null : JsonSerializer.SerializeToElement(before),
            After: JsonSerializer.SerializeToElement(snapshot)), ct).ConfigureAwait(false);
        await outbox.AppendAsync(new IntegrationEvent("iam.invitation_changed", 1, null, "iam.invitation", id, version,
            JsonSerializer.SerializeToElement(new { invitationId = id, version, action })), ct).ConfigureAwait(false);
    }
    private static object Snapshot(IamInvitation inv) => new
    {
        inv.Id,
        inv.TargetUserId,
        inv.InitialRoleId,
        inv.InitialRolePolicyVersion,
        inv.InitialCompanyId,
        inv.InitialRequiresApproval,
        inv.Status,
        inv.ExpiresAt,
        inv.Version,
        inv.Checksum,
    };
    private static string? NormalizeOptionalName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        if (trimmed.Length > 200) throw Invalid("recipientDisplayName", "Tên hiển thị tối đa 200 ký tự.");
        return trimmed;
    }
    private static void ReplayError(IdempotencyResult replay)
    {
        if (replay.ErrorCode is not null)
            throw new ErpException(new ErpError(replay.ErrorCode, Enum.TryParse<ErrorKind>(replay.ErrorKind, out var kind) ? kind : ErrorKind.BusinessRule, replay.ErrorMessage ?? "Request trước đã bị từ chối."));
    }
    private static void ValidateText(string? value, string field, int max) { if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max) throw Invalid(field, $"Bắt buộc, tối đa {max} ký tự."); }
    private static ErpException Invalid(string field, string message) => new(PlatformErrors.InvalidField(field, "iam.input.invalid", message));
    private static ErpException Missing(string type) => new(PlatformErrors.NotFound(type));
    private static ErpException Conflict() => new(new ErpError("iam.invitation.conflict", ErrorKind.Conflict, "Lời mời, thành viên hoặc vai trò đã thay đổi."));
    private static ErpException SodConflict() => new(new ErpError("iam.sod.grant_conflict", ErrorKind.Forbidden, "Tập quyền xung đột SoD."));
}
