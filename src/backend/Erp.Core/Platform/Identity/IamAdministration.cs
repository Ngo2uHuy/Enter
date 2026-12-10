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
public sealed class IamAdministration(ITransactionRunner transactions, IIamAdministrationStore store,
    IPermissionService permissions, PermissionCatalog catalog, IExecutionScopeAccessor scopes, IClock clock,
    IIdGenerator ids, IAuditWriter audit, IOutboxWriter outbox, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<PermissionDefinition>> CatalogAsync(CancellationToken cancellationToken)
        => ReadAsync(IamPermissions.RoleView, _ => Task.FromResult<IReadOnlyList<PermissionDefinition>>(catalog.All.OrderBy(item => item.Key.Value, StringComparer.Ordinal).ToList()), cancellationToken);

    public Task<IReadOnlyList<IamRole>> RolesAsync(string? after, int limit, CancellationToken cancellationToken)
    {
        ValidateLimit(limit);
        return ReadAsync(IamPermissions.RoleView, ct => store.ListRolesAsync(after, limit, ct), cancellationToken);
    }
    public Task<IamRole> RoleAsync(Guid id, CancellationToken cancellationToken)
        => ReadAsync(IamPermissions.RoleView, ct => RequiredRoleAsync(id, ct), cancellationToken);
    public Task<IReadOnlyList<IamRoleChange>> RoleChangesAsync(Guid id, long? before, int limit, CancellationToken cancellationToken)
    {
        ValidateLimit(limit);
        if (before is <= 0) throw Invalid("cursor", "Cursor phải là revision dương.");
        return ReadAsync(IamPermissions.RoleView, async ct =>
        {
            await RequiredRoleAsync(id, ct).ConfigureAwait(false);
            return await store.ListRoleChangesAsync(id, before, limit, ct).ConfigureAwait(false);
        }, cancellationToken);
    }
    public Task<IReadOnlyList<IamMember>> MembersAsync(Guid? after, int limit, CancellationToken cancellationToken)
    {
        ValidateLimit(limit);
        return ReadAsync(IamPermissions.UserView, ct => store.ListMembersAsync(after, limit, ct), cancellationToken);
    }
    public Task<IamMember> MemberAsync(Guid id, CancellationToken cancellationToken)
        => ReadAsync(IamPermissions.UserView, async ct => await store.GetMemberAsync(id, ct).ConfigureAwait(false) ?? throw Missing("membership"), cancellationToken);

    public Task<IamMember> ChangeMemberStateAsync(Guid id, long version, bool endMembership, string reason, CancellationToken cancellationToken)
    {
        ValidateText(reason, "reason", 500);
        return MutateAsync(endMembership ? IamPermissions.MembershipEnd : IamPermissions.UserSuspend, async ct =>
        {
            await permissions.RequireAsync(IamPermissions.UserView, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
            {
                ReplayError(replay);
                if (replay.ResourceType != "iam.membership" || replay.ResourceId != id) throw Conflict();
                return await store.GetMemberAsync(id, ct).ConfigureAwait(false) ?? throw Missing("membership");
            }
            var member = await store.GetMemberAsync(id, ct).ConfigureAwait(false) ?? throw Missing("membership");
            Version(member.Version, version);
            if (member.UserId == Actor) throw new ErpException(new ErpError("iam.membership.self_change", ErrorKind.Forbidden, "Không tự khóa hoặc kết thúc membership của chính mình qua quản trị."));
            if (endMembership ? member.State is not ("active" or "invited" or "locked") : member.State != "active") throw Conflict();
            var revokedCount = await store.RevokeMemberGrantsAsync(id, reason.Trim(), ct).ConfigureAwait(false);
            await store.SetMemberStateAsync(member, endMembership ? "ended" : "locked", reason.Trim(), ct).ConfigureAwait(false);
            var current = await store.GetMemberAsync(id, ct).ConfigureAwait(false) ?? throw Missing("membership");
            await RecordAsync("membership." + (endMembership ? "ended" : "locked"), id, current.Version,
                new { current.Id, current.State, current.Version, revokedGrantCount = revokedCount }, reason, ct,
                new { member.Id, member.State, member.Version }, capabilityId: "IAM-02").ConfigureAwait(false);
            await CompleteAsync("iam.membership", id, current.Version, 200, ct).ConfigureAwait(false);
            return current;
        }, cancellationToken);
    }
    public Task<IReadOnlyList<IamGrant>> GrantsAsync(Guid? after, int limit, CancellationToken cancellationToken)
    {
        ValidateLimit(limit);
        return ReadAsync(IamPermissions.GrantView, ct => store.ListGrantsAsync(after, limit, ct), cancellationToken);
    }
    public Task<IamGrant> GrantAsync(Guid id, CancellationToken cancellationToken)
        => ReadAsync(IamPermissions.GrantView, async ct => await store.GetGrantAsync(id, ct).ConfigureAwait(false) ?? throw Missing("grant"), cancellationToken);

    public Task<IamRoleResult> SaveRoleAsync(SaveIamRole command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateText(command.Name, "name", 200);
        ValidateText(command.Reason, "reason", 500);
        if (string.IsNullOrEmpty(command.Code) || command.Code.Length > 50 || !command.Code.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
            throw Invalid("code", "Mã role chỉ gồm chữ/số ASCII, dấu -/_, tối đa 50 ký tự.");
        var keys = NormalizeKeys(command.Permissions);
        return MutateAsync(command.Id is null ? IamPermissions.RoleCreate : IamPermissions.RoleEdit, async ct =>
        {
            await permissions.RequireAsync(IamPermissions.RoleView, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
            {
                ReplayError(replay);
                if (replay.ResourceType != "iam.role_revision" || replay.ResourceId is not { } changeId) throw Conflict();
                var old = await RequiredChangeAsync(changeId, ct).ConfigureAwait(false);
                return new IamRoleResult(await RequiredRoleAsync(old.RoleId, ct).ConfigureAwait(false), old);
            }

            IamRole role;
            if (command.Id is { } id)
            {
                role = await RequiredRoleAsync(id, ct).ConfigureAwait(false);
                Version(role.Version, command.Version);
                if (role.State != "active" || role.Code != command.Code) throw Conflict();
            }
            else
            {
                role = new IamRole(ids.NewId(), command.Code, command.Name.Trim(), 1, 0, 0, "active", []);
                await store.CreateRoleAsync(role, ct).ConfigureAwait(false);
            }

            var before = new { role.Id, role.Name, role.PolicyVersion, role.Permissions, role.State };
            var added = keys.Except(role.Permissions, StringComparer.Ordinal).ToArray();
            var removed = role.Permissions.Except(keys, StringComparer.Ordinal).ToArray();
            if (added.Length > 0 && removed.Length > 0) throw Invalid("permissions", "Tách thu hồi quyền khỏi yêu cầu cấp thêm để giảm quyền có hiệu lực ngay.");
            var needsApproval = added.Length > 0 && (added.Any(key => IamIntegrity.IsSensitive(catalog.Get(new PermissionKey(key))))
                || await store.UserHasRoleAsync(Actor, role.Id, ct).ConfigureAwait(false));
            if (added.Length > 0) await EnsureSodAsync(role.Id, keys, null, ct).ConfigureAwait(false);
            var change = new IamRoleChange(ids.NewId(), role.Id, checked(Math.Max(role.LastRevision, role.PolicyVersion) + 1), role.PolicyVersion, command.Name.Trim(), keys,
                needsApproval, needsApproval ? "pending_approval" : "active", Actor, "", command.Reason.Trim());
            change = change with { Checksum = IamIntegrity.RoleHash(Tenant, change) };
            await store.InsertRoleChangeAsync(change, ct).ConfigureAwait(false);
            if (!needsApproval) await store.ApplyRoleChangeAsync(change, ct).ConfigureAwait(false);
            role = await RequiredRoleAsync(role.Id, ct).ConfigureAwait(false);
            await RecordAsync("role." + (needsApproval ? "proposed" : "changed"), role.Id, role.Version,
                new { roleId = role.Id, role.Code, role.PolicyVersion, role.Permissions, changeId = change.Id, change.Revision, change.Checksum, change.Status }, command.Reason, ct, before).ConfigureAwait(false);
            await CompleteAsync("iam.role_revision", change.Id, role.Version, command.Id is null ? 201 : 200, ct).ConfigureAwait(false);
            return new IamRoleResult(role, change);
        }, cancellationToken);
    }

    public Task<IamRoleResult> ApproveRoleAsync(Guid roleId, ReviewIamChange command, CancellationToken cancellationToken)
    {
        ValidateText(command.Reason, "reason", 500);
        return MutateAsync(IamPermissions.Approve, async ct =>
        {
            await permissions.RequireAsync(IamPermissions.RoleView, ct).ConfigureAwait(false);
            var changeId = command.Id;
            if (idempotency.Replay is { } replay)
            {
                ReplayError(replay);
                if (replay.ResourceType != "iam.role_revision" || replay.ResourceId is not { } replayId) throw Conflict();
                changeId = replayId;
            }
            var change = await RequiredChangeAsync(changeId, ct).ConfigureAwait(false);
            if (change.RoleId != roleId) throw Missing("role change");
            var role = await RequiredRoleAsync(roleId, ct).ConfigureAwait(false);
            if (idempotency.Replay is not null) return new IamRoleResult(role, change);
            Version(role.Version, command.Version);
            if (role.State != "active" || change.Status != "pending_approval" || change.Revision != role.LastRevision || change.BasePolicyVersion != role.PolicyVersion) throw Conflict();
            IamIntegrity.Verify(change.Checksum, command.Checksum);
            if (change.ProposedBy == Actor || await store.UserHasRoleAsync(Actor, roleId, ct).ConfigureAwait(false))
                throw new ErpException(new ErpError("iam.approval.independent_required", ErrorKind.Forbidden, "Người duyệt phải độc lập với người đề xuất và người nhận quyền mở rộng."));
            _ = NormalizeKeys(change.Permissions);
            var before = new { role.Id, role.Name, role.PolicyVersion, role.Permissions };
            await EnsureSodAsync(roleId, change.Permissions, null, ct).ConfigureAwait(false);
            await store.ApplyRoleChangeAsync(change, ct).ConfigureAwait(false);
            role = await RequiredRoleAsync(roleId, ct).ConfigureAwait(false);
            change = await RequiredChangeAsync(changeId, ct).ConfigureAwait(false);
            await RecordAsync("role.changed", role.Id, role.Version, new { roleId = role.Id, role.PolicyVersion, role.Permissions, changeId = change.Id, change.Checksum }, command.Reason, ct, before).ConfigureAwait(false);
            await CompleteAsync("iam.role_revision", change.Id, role.Version, 200, ct).ConfigureAwait(false);
            return new IamRoleResult(role, change);
        }, cancellationToken);
    }

    public Task<IamRole> RetireRoleAsync(Guid id, long version, string reason, CancellationToken cancellationToken)
    {
        ValidateText(reason, "reason", 500);
        return MutateAsync(IamPermissions.RoleEdit, async ct =>
        {
            await permissions.RequireAsync(IamPermissions.RoleView, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
            {
                ReplayError(replay);
                if (replay.ResourceType != "iam.role" || replay.ResourceId != id) throw Conflict();
                return await RequiredRoleAsync(id, ct).ConfigureAwait(false);
            }
            var role = await RequiredRoleAsync(id, ct).ConfigureAwait(false);
            Version(role.Version, version);
            if (role.State != "active") throw Conflict();
            var before = new { role.Id, role.State, role.PolicyVersion };
            await store.RetireRoleAsync(role, ct).ConfigureAwait(false);
            role = await RequiredRoleAsync(id, ct).ConfigureAwait(false);
            await RecordAsync("role.retired", id, role.Version, new { role.Id, role.State }, reason, ct, before).ConfigureAwait(false);
            await CompleteAsync("iam.role", id, role.Version, 200, ct).ConfigureAwait(false);
            return role;
        }, cancellationToken);
    }

    public Task<IamGrant> ProposeGrantAsync(ProposeIamGrant command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateText(command.Reason, "reason", 500);
        return MutateAsync(IamPermissions.GrantAssign, async ct =>
        {
            await permissions.RequireAsync(IamPermissions.GrantView, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay) return await ReplayGrantAsync(replay, ct).ConfigureAwait(false);
            var role = await RequiredRoleAsync(command.RoleId, ct).ConfigureAwait(false);
            if (role.PolicyVersion != command.RolePolicyVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (role.State != "active" || role.PolicyVersion == 0) throw Conflict();
            var member = await ActiveMemberAsync(command.MembershipId, ct).ConfigureAwait(false);
            Version(member.Version, command.MembershipVersion);
            if (member.UserId == Actor) throw new ErpException(new ErpError("iam.grant.self_assign", ErrorKind.Forbidden, "Không tự gán role cho chính mình."));
            if (command.CompanyId is { } company && !await store.CompanyExistsAsync(company, ct).ConfigureAwait(false)) throw Missing("company");
            var now = clock.UtcNow;
            if (command.EffectiveFrom is { } requested && requested < now) throw Invalid("effectiveFrom", "Không cấp quyền hồi tố.");
            var from = IamIntegrity.Normalize(command.EffectiveFrom ?? now);
            var to = command.EffectiveTo is { } end ? IamIntegrity.Normalize(end) : (DateTimeOffset?)null;
            ValidateInterval(member, from, to);
            var sensitive = role.Permissions.Any(key => IamIntegrity.IsSensitive(catalog.Get(new PermissionKey(key))));
            var grant = new IamGrant(ids.NewId(), member.Id, member.UserId, role.Id, role.PolicyVersion, command.CompanyId,
                from, to, sensitive ? "pending_approval" : "active", 1, sensitive, Actor, null, "", command.Reason.Trim());
            grant = grant with { Checksum = IamIntegrity.GrantHash(Tenant, grant) };
            if (await store.GrantOverlapsAsync(grant, ct).ConfigureAwait(false)) throw new ErpException(new ErpError("iam.grant.duplicate", ErrorKind.Conflict, "Đã có grant cùng role/scope với thời gian chồng nhau."));
            await EnsureSodAsync(null, role.Permissions, grant, ct).ConfigureAwait(false);
            await store.InsertGrantAsync(grant, ct).ConfigureAwait(false);
            await RecordAsync("grant." + (sensitive ? "proposed" : "activated"), grant.Id, 1,
                GrantSnapshot(grant), command.Reason, ct).ConfigureAwait(false);
            await CompleteAsync("iam.grant", grant.Id, 1, 201, ct).ConfigureAwait(false);
            return grant;
        }, cancellationToken);
    }

    public Task<IamGrant> ReviewGrantAsync(ReviewIamChange command, bool revoke, CancellationToken cancellationToken)
    {
        ValidateText(command.Reason, "reason", 500);
        return MutateAsync(revoke ? IamPermissions.GrantRevoke : IamPermissions.Approve, async ct =>
        {
            await permissions.RequireAsync(IamPermissions.GrantView, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay) return await ReplayGrantAsync(replay, ct).ConfigureAwait(false);
            // Thu hồi chỉ giảm quyền: vẫn cho phép xử lý record legacy/checksum lỗi theo ID/version trong tenant.
            var grant = revoke ? await store.GetGrantAsync(command.Id, ct).ConfigureAwait(false) ?? throw Missing("grant")
                : await RequiredGrantAsync(command.Id, ct).ConfigureAwait(false);
            var before = GrantSnapshot(grant);
            Version(grant.Version, command.Version);
            if (grant.State is not ("active" or "pending_approval")) throw Conflict();
            IamIntegrity.Verify(grant.Checksum, command.Checksum);
            if (!revoke)
            {
                if (grant.State != "pending_approval" || !grant.RequiresApproval) throw Conflict();
                if (grant.ProposedBy == Actor || grant.UserId == Actor)
                    throw new ErpException(new ErpError("iam.approval.independent_required", ErrorKind.Forbidden, "Người duyệt phải khác người đề xuất và người nhận quyền."));
                var role = await RequiredRoleAsync(grant.RoleId, ct).ConfigureAwait(false);
                if (role.State != "active" || role.PolicyVersion != grant.RolePolicyVersion) throw Conflict();
                var member = await ActiveMemberAsync(grant.MembershipId, ct).ConfigureAwait(false);
                ValidateInterval(member, grant.EffectiveFrom, grant.EffectiveTo);
                if (grant.EffectiveTo <= clock.UtcNow) throw Conflict();
                if (grant.CompanyId is { } company && !await store.CompanyExistsAsync(company, ct).ConfigureAwait(false)) throw Missing("company");
                if (await store.GrantOverlapsAsync(grant, ct).ConfigureAwait(false)) throw Conflict();
                await EnsureSodAsync(null, role.Permissions, grant, ct).ConfigureAwait(false);
            }
            await store.SetGrantStateAsync(grant, revoke ? "revoked" : "active", revoke ? null : Actor, command.Reason.Trim(), ct).ConfigureAwait(false);
            grant = revoke ? await store.GetGrantAsync(grant.Id, ct).ConfigureAwait(false) ?? throw Missing("grant")
                : await RequiredGrantAsync(grant.Id, ct).ConfigureAwait(false);
            await RecordAsync("grant." + (revoke ? "revoked" : "activated"), grant.Id, grant.Version, GrantSnapshot(grant), command.Reason, ct, before).ConfigureAwait(false);
            await CompleteAsync("iam.grant", grant.Id, grant.Version, 200, ct).ConfigureAwait(false);
            return grant;
        }, cancellationToken);
    }

    private Guid Tenant => scopes.Current.RequiredTenant.Value;
    private Guid Actor => scopes.Current.RequiredUser.Value;
    private void RequireTenantScope()
    {
        if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null) throw new ErpException(PlatformErrors.Forbidden("iam.tenant_scope"));
        _ = Actor; _ = Tenant;
    }
    private Task<T> ReadAsync<T>(PermissionKey permission, Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
        => transactions.ReadAsync(async ct => { RequireTenantScope(); await permissions.RequireAsync(permission, ct).ConfigureAwait(false); return await work(ct).ConfigureAwait(false); }, cancellationToken);
    private Task<T> MutateAsync<T>(PermissionKey permission, Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await store.LockPolicyAsync(ct).ConfigureAwait(false);
            await permissions.RequireAsync(permission, ct).ConfigureAwait(false);
            return await work(ct).ConfigureAwait(false);
        }, cancellationToken);
    private async Task<IamRole> RequiredRoleAsync(Guid id, CancellationToken ct) => await store.GetRoleAsync(id, ct).ConfigureAwait(false) ?? throw Missing("role");
    private async Task<IamRoleChange> RequiredChangeAsync(Guid id, CancellationToken ct)
    {
        var change = await store.GetRoleChangeAsync(id, ct).ConfigureAwait(false) ?? throw Missing("role change");
        IamIntegrity.Verify(change.Checksum, IamIntegrity.RoleHash(Tenant, change));
        return change;
    }
    private async Task<IamGrant> RequiredGrantAsync(Guid id, CancellationToken ct)
    {
        var grant = await store.GetGrantAsync(id, ct).ConfigureAwait(false) ?? throw Missing("grant");
        IamIntegrity.Verify(grant.Checksum, IamIntegrity.GrantHash(Tenant, grant));
        return grant;
    }
    private async Task<IamMember> ActiveMemberAsync(Guid id, CancellationToken ct)
    {
        var member = await store.GetMemberAsync(id, ct).ConfigureAwait(false) ?? throw Missing("membership");
        if (member.State != "active" || member.UserState != "active" || member.EffectiveTo <= clock.UtcNow) throw Conflict();
        return member;
    }
    private async Task EnsureSodAsync(Guid? roleId, IReadOnlyList<string> keys, IamGrant? grant, CancellationToken ct)
    {
        var conflicts = await store.FindConflictsAsync(roleId, keys, grant, catalog.SodRules, ct).ConfigureAwait(false);
        if (conflicts.Count != 0)
            throw new ErpException(new ErpError("iam.sod.grant_conflict", ErrorKind.Forbidden, "Tập quyền xung đột SoD; cần tách nhiệm vụ hoặc review GRC theo rule, không tự bỏ kiểm soát."));
    }
    private IReadOnlyList<string> NormalizeKeys(IReadOnlyList<string>? values)
    {
        if (values is null || values.Count > 1000 || values.Distinct(StringComparer.Ordinal).Count() != values.Count) throw Invalid("permissions", "Cần danh sách key riêng biệt, tối đa 1000 key.");
        var known = catalog.All.Select(definition => definition.Key.Value).ToHashSet(StringComparer.Ordinal);
        if (values.Any(key => key is null || !known.Contains(key))) throw Invalid("permissions", "Permission chưa đăng ký hoặc có wildcard.");
        return values.Order(StringComparer.Ordinal).ToArray();
    }
    private static void ValidateInterval(IamMember member, DateTimeOffset from, DateTimeOffset? to)
    {
        if (to <= from || from < member.EffectiveFrom || (member.EffectiveTo is { } until && (to is null || to > until)))
            throw Invalid("effectiveTo", "Grant phải nằm trong thời gian membership và có khoảng hiệu lực hợp lệ.");
    }
    private async Task<IamGrant> ReplayGrantAsync(IdempotencyResult replay, CancellationToken ct)
    {
        ReplayError(replay);
        if (replay.ResourceType != "iam.grant" || replay.ResourceId is not { } id) throw Conflict();
        var grant = await store.GetGrantAsync(id, ct).ConfigureAwait(false) ?? throw Missing("grant");
        if (grant.State != "revoked") IamIntegrity.Verify(grant.Checksum, IamIntegrity.GrantHash(Tenant, grant));
        return grant;
    }
    private Task CompleteAsync(string type, Guid id, long version, int status, CancellationToken ct)
        => idempotency.CompleteAsync(new(status, type, id, version, null, null, null, null), ct);
    private async Task RecordAsync(string action, Guid id, long version, object snapshot, string reason, CancellationToken ct, object? before = null, string capabilityId = "IAM-03")
    {
        var data = JsonSerializer.SerializeToElement(snapshot);
        await audit.WriteAsync(new AuditEntry("iam." + action, "iam.authority", id, capabilityId, reason.Trim(), Before: before is null ? null : JsonSerializer.SerializeToElement(before), After: data), ct).ConfigureAwait(false);
        var invalidation = JsonSerializer.SerializeToElement(new { resourceId = id, version, action });
        await outbox.AppendAsync(new IntegrationEvent("iam.permissions_changed", 1, null, "iam.authority", id, version, invalidation), ct).ConfigureAwait(false);
    }
    private static object GrantSnapshot(IamGrant grant) => new { grant.Id, grant.MembershipId, grant.RoleId, grant.CompanyId, grant.RolePolicyVersion, grant.State, grant.Version, grant.Checksum };
    private static void ReplayError(IdempotencyResult replay)
    {
        if (replay.ErrorCode is not null) throw new ErpException(new ErpError(replay.ErrorCode, Enum.TryParse<ErrorKind>(replay.ErrorKind, out var kind) ? kind : ErrorKind.BusinessRule, replay.ErrorMessage ?? "Request trước đã bị từ chối."));
    }
    private static void Version(long actual, long? expected) { if (expected is null) throw new ErpException(PlatformErrors.VersionRequired()); if (actual != expected) throw new ErpException(PlatformErrors.VersionMismatch()); }
    private static void ValidateLimit(int limit) { if (limit is < 1 or > 100) throw Invalid("limit", "limit từ 1..100."); }
    private static void ValidateText(string? value, string field, int max) { if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max) throw Invalid(field, $"Bắt buộc, tối đa {max} ký tự."); }
    private static ErpException Invalid(string field, string message) => new(PlatformErrors.InvalidField(field, "iam.input.invalid", message));
    private static ErpException Missing(string type) => new(PlatformErrors.NotFound(type));
    private static ErpException Conflict() => new(new ErpError("iam.change.conflict", ErrorKind.Conflict, "Role, membership hoặc yêu cầu đã thay đổi; tải lại trước khi tiếp tục."));
}
