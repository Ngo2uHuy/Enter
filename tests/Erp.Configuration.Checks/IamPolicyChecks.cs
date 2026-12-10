using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Configuration;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;

namespace Erp.Configuration.Checks;

/// <summary>Policy unit cases, chạy ở WP-10. Fake store không chứng minh SQL SoD/RLS/commit constraints hoặc transaction rollback.</summary>
[Capability("IAM-01")]
[Capability("IAM-02")]
[Capability("IAM-03")]
[Capability("IAM-06")]
internal static class IamPolicyChecks
{
    public static async Task RunAsync()
    {
        var self = new Fixture();
        self.Store.Member = self.Store.Member with { UserId = self.Actor };
        await Reject(() => self.Handler.ProposeGrantAsync(self.Proposal(), default), "iam.grant.self_assign");
        Assert(self.Store.Writes == 0, "Self assignment must not write authority.");

        var stale = new Fixture();
        await Reject(() => stale.Handler.ProposeGrantAsync(stale.Proposal() with { RolePolicyVersion = 99 }, default), "platform.concurrency.version_mismatch");
        Assert(stale.Store.Writes == 0, "Grant must bind the role policy viewed by the caller.");
        var staleMember = new Fixture();
        await Reject(() => staleMember.Handler.ProposeGrantAsync(staleMember.Proposal() with { MembershipVersion = 99 }, default), "platform.concurrency.version_mismatch");
        var lockedAccount = new Fixture();
        lockedAccount.Store.Member = lockedAccount.Store.Member with { UserState = "locked" };
        await Reject(() => lockedAccount.Handler.ProposeGrantAsync(lockedAccount.Proposal(), default), "iam.change.conflict");

        var pending = new Fixture();
        var proposed = await pending.Handler.ProposeGrantAsync(pending.Proposal(), default);
        Assert(proposed.State == "pending_approval" && proposed.RequiresApproval && proposed.ApprovedBy is null, "Sensitive grant must not activate on proposal.");
        Assert(pending.Events.Audits.Single().CapabilityId == "IAM-03", "Grant audit must retain IAM-03 attribution.");
        IamIntegrity.Verify(proposed.Checksum, IamIntegrity.GrantHash(pending.Tenant, proposed));
        await Reject(() => { IamIntegrity.Verify(proposed.Checksum, IamIntegrity.GrantHash(pending.Tenant, proposed with { CompanyId = null })); return Task.CompletedTask; }, "iam.change.integrity_invalid");

        var proposer = new Fixture();
        proposer.Store.Grant = proposer.Grant(proposedBy: proposer.Actor);
        await Reject(() => proposer.Handler.ReviewGrantAsync(proposer.Review(), false, default), "iam.approval.independent_required");
        Assert(proposer.Store.Writes == 0, "Proposer cannot approve the grant.");

        var beneficiary = new Fixture();
        beneficiary.Store.Grant = beneficiary.Grant(userId: beneficiary.Actor);
        await Reject(() => beneficiary.Handler.ReviewGrantAsync(beneficiary.Review(), false, default), "iam.approval.independent_required");

        var independent = new Fixture();
        independent.Store.Grant = independent.Grant();
        var activated = await independent.Handler.ReviewGrantAsync(independent.Review(), false, default);
        Assert(activated.State == "active" && activated.ApprovedBy == independent.Actor, "Independent approval must bind approver and activate.");

        var roleChanged = new Fixture();
        roleChanged.Store.Grant = roleChanged.Grant();
        roleChanged.Store.Role = roleChanged.Store.Role with { PolicyVersion = 2 };
        await Reject(() => roleChanged.Handler.ReviewGrantAsync(roleChanged.Review(), false, default), "iam.change.conflict");
        Assert(roleChanged.Store.Writes == 0, "Pending grant cannot silently acquire a changed role policy.");

        var revoke = new Fixture();
        revoke.Store.Grant = revoke.Grant("active") with { Checksum = "" };
        revoke.Store.Role = revoke.Store.Role with { State = "retired" };
        revoke.Store.Member = revoke.Store.Member with { State = "locked" };
        var revoked = await revoke.Handler.ReviewGrantAsync(revoke.Review(), true, default);
        Assert(revoked.State == "revoked", "Emergency reduction must work despite retired role/locked member/legacy checksum.");

        var replay = new Fixture();
        replay.Store.Grant = replay.Grant("active");
        replay.Context.SetReplay(new("iam.grant.revoke", "request-key", "hash"), new(200, "iam.grant", replay.Store.Grant.Id, 2, null, null, null, null));
        replay.Permissions.Denied = IamPermissions.GrantRevoke.Value;
        await Reject(() => replay.Handler.ReviewGrantAsync(replay.Review(), true, default), "platform.authorization.forbidden");
        Assert(replay.Store.Writes == 0, "Replay must recheck current authority.");

        var ownRole = new Fixture();
        ownRole.Store.Role = ownRole.Store.Role with { Permissions = [IamPermissions.RoleView.Value] };
        ownRole.Store.HasRole = true;
        var change = await ownRole.Handler.SaveRoleAsync(new(ownRole.Store.Role.Id, 1, "OPS", "Operations",
            [IamPermissions.RoleView.Value, ConfigPermissions.ValueView.Value], "Add read access"), default);
        Assert(change.Change.Status == "pending_approval" && ownRole.Store.Applied == 0, "Editing an owned role cannot self-activate even a read-only expansion.");
        Assert(ownRole.Events.Audits.Single().CapabilityId == "IAM-03", "Role audit must retain IAM-03 attribution.");

        var mixed = new Fixture();
        await Reject(() => mixed.Handler.SaveRoleAsync(new(mixed.Store.Role.Id, 1, "OPS", "Operations", [IamPermissions.RoleView.Value], "Replace privileges"), default), "platform.validation.failed");
        Assert(mixed.Store.Writes == 0, "Removal cannot be delayed behind an expansion request.");

        var scope = new Fixture(companyScope: true);
        await Reject(() => scope.Handler.RolesAsync(null, 50, default), "platform.authorization.forbidden");
        var unknown = new Fixture();
        await Reject(() => unknown.Handler.SaveRoleAsync(new(null, null, "NEW", "New", ["fin.*"], "Wildcard"), default), "platform.validation.failed");

        var selfLock = new Fixture();
        selfLock.Store.Member = selfLock.Store.Member with { UserId = selfLock.Actor };
        await Reject(() => selfLock.Handler.ChangeMemberStateAsync(selfLock.Store.Member.Id, 1, false, "Lock own access", default), "iam.membership.self_change");
        Assert(selfLock.Store.Writes == 0, "Self lock must fail before revoking grants.");
        var staleLock = new Fixture();
        await Reject(() => staleLock.Handler.ChangeMemberStateAsync(staleLock.Store.Member.Id, 99, true, "End access", default), "platform.concurrency.version_mismatch");
        Assert(staleLock.Store.Writes == 0, "Stale member state must not revoke grants.");
        var locked = new Fixture();
        locked.Store.Grant = locked.Grant("pending_approval");
        var lockedMember = await locked.Handler.ChangeMemberStateAsync(locked.Store.Member.Id, 1, false, "Suspend tenant membership", default);
        Assert(lockedMember.State == "locked" && locked.Store.Grant.State == "revoked", "Membership lock must revoke pending grants.");
        Assert(locked.Events.Audits.Single().CapabilityId == "IAM-02", "Membership lock audit must use IAM-02 attribution.");
        var end = new Fixture();
        end.Store.Grant = end.Grant("active");
        var ended = await end.Handler.ChangeMemberStateAsync(end.Store.Member.Id, 1, true, "End tenant membership", default);
        Assert(ended.State == "ended" && end.Store.Grant.State == "revoked" && ended.Version == 2, "Membership end must reduce grants before changing state.");
        Assert(end.Events.Audits.Single().CapabilityId == "IAM-02", "Membership end audit must use IAM-02 attribution.");
        var writes = end.Store.Writes;
        end.Context.SetReplay(new("iam.membership.end", "request-key", "hash"), new(200, "iam.membership", ended.Id, ended.Version, null, null, null, null));
        await end.Handler.ChangeMemberStateAsync(ended.Id, 1, true, "End tenant membership", default);
        Assert(end.Store.Writes == writes, "Membership replay must not repeat state writes.");
        Assert(end.Events.Audits.Count == 1 && end.Events.Outbox.Count == 1, "Membership replay must not duplicate audit or outbox events.");
        await SessionChecksAsync().ConfigureAwait(false);
        await InvitationPolicyChecks.RunAsync().ConfigureAwait(false);
        await AuthPolicyChecks.RunAsync().ConfigureAwait(false);
        await FoundationPolicyChecks.RunAsync().ConfigureAwait(false);
        await GovernancePolicyChecks.RunAsync().ConfigureAwait(false);
        await ConfigGovernanceChecks.RunAsync().ConfigureAwait(false);
        await Erp.Core.Modules.MasterData.Contracts.MasterDataPolicyChecks.RunAsync().ConfigureAwait(false);
    }

    private static async Task SessionChecksAsync()
    {
        var owner = new Fixture();
        owner.SessionData.Row = owner.SessionData.Row with { UserId = owner.Actor };
        owner.Permissions.Denied = IamPermissions.SessionView.Value;
        var own = await owner.Sessions.ListAsync(true, null, 50, Id(99), default);
        Assert(own.Count == 1 && owner.SessionData.FilterOwner == owner.Actor, "Own listing must filter by verified actor, without admin rights.");
        await Reject(() => owner.Sessions.ListAsync(false, null, 50, Id(99), default), "platform.authorization.forbidden");
        var revoked = await owner.Sessions.RevokeAsync(owner.SessionData.Row.Id, 1, "Lost remote browser", Id(99), default);
        Assert(revoked.State == "revoked" && owner.Events.Audits.Single().CapabilityId == "IAM-01" && owner.Events.Outbox.Count == 1, "Owner remote tenant revoke must record IAM-01 effects.");
        owner.Context.SetReplay(new("iam.session.revoke", "request-key", "hash"), new(200, "iam.session", revoked.Id, revoked.Version, null, null, null, null));
        await owner.Sessions.RevokeAsync(revoked.Id, 1, "Lost remote browser", Id(99), default);
        Assert(owner.SessionData.Writes == 1 && owner.Events.Audits.Count == 1 && owner.Events.Outbox.Count == 1, "Session revoke replay must not duplicate effects.");

        var denied = new Fixture();
        denied.Permissions.Denied = IamPermissions.SessionRevoke.Value;
        await Reject(() => denied.Sessions.RevokeAsync(denied.SessionData.Row.Id, 1, "Reduce access", Id(99), default), "platform.authorization.forbidden");
        Assert(denied.SessionData.Writes == 0, "Non-owner needs revoke permission.");
        denied.Context.SetReplay(new("iam.session.revoke", "request-key", "hash"), new(200, "iam.session", denied.SessionData.Row.Id, 2, null, null, null, null));
        await Reject(() => denied.Sessions.RevokeAsync(denied.SessionData.Row.Id, 1, "Reduce access", Id(99), default), "platform.authorization.forbidden");

        var current = new Fixture();
        current.SessionData.Row = current.SessionData.Row with { UserId = current.Actor, Current = true };
        await Reject(() => current.Sessions.RevokeAsync(current.SessionData.Row.Id, 1, "Close current", Id(99), default), "iam.session.current_requires_logout");
        Assert(current.SessionData.Writes == 0, "Current binding cannot destroy its own replay authorization.");
        var stale = new Fixture();
        await Reject(() => stale.Sessions.RevokeAsync(stale.SessionData.Row.Id, 2, "Reduce access", Id(99), default), "platform.concurrency.version_mismatch");
        Assert(stale.SessionData.Writes == 0, "Stale session version cannot revoke.");
        var company = new Fixture(companyScope: true);
        await Reject(() => company.Sessions.ListAsync(true, null, 50, Id(99), default), "platform.authorization.forbidden");
        var expired = new Fixture();
        expired.SessionData.Row = expired.SessionData.Row with { State = "expired" };
        await Reject(() => expired.Sessions.RevokeAsync(expired.SessionData.Row.Id, 1, "Reduce access", Id(99), default), "iam.session.conflict");
        await Reject(() => expired.Sessions.ListAsync(true, null, 101, Id(99), default), "platform.validation.failed");
        foreach (var lifetime in new[] { new SessionLifetime(0, 10), new SessionLifetime(241, 10), new SessionLifetime(30, 25), new SessionLifetime(120, 1) })
        {
            var rejected = false;
            try { lifetime.Validate(); } catch (ArgumentOutOfRangeException) { rejected = true; }
            Assert(rejected, "Invalid session lifetimes must fail configuration validation.");
        }
    }

    private static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static async Task Reject(Func<Task> action, string code)
    {
        try { await action().ConfigureAwait(false); }
        catch (ErpException exception) when (exception.Error.Code == code) { return; }
        throw new InvalidOperationException("Expected IAM rejection: " + code);
    }
    private static Guid Id(int value) => Guid.Parse("00000000-0000-0000-0000-" + value.ToString("D12", System.Globalization.CultureInfo.InvariantCulture));

    private sealed class Fixture
    {
        public Guid Tenant => Id(1);
        public Guid Actor => Id(3);
        public Store Store { get; } = new();
        public Grants Permissions { get; } = new();
        public IdempotencyContext Context { get; } = new();
        public Sink Events { get; } = new();
        public SessionStore SessionData { get; } = new();
        public SessionAdministration Sessions { get; }
        public IamAdministration Handler { get; }
        public Fixture(bool companyScope = false)
        {
            var accessor = new ExecutionScopeAccessor();
            accessor.Set(companyScope ? ExecutionScope.ForCompany(new(Tenant), new(Id(2)), new(Actor), "iam-check")
                : ExecutionScope.ForTenant(new(Tenant), new(Actor), "iam-check"));
            var clock = new Clock();
            Handler = new(new Transactions(), Store, Permissions, new PermissionCatalog([new IamPermissionModule(), new ConfigPermissionModule()]),
                accessor, clock, new UuidV7Generator(clock), Events, Events, new(Context, new NoIdempotencyIo()));
            Sessions = new(new Transactions(), SessionData, Store, Permissions, accessor, Events, Events, new(Context, new NoIdempotencyIo()));
        }
        public ProposeIamGrant Proposal() => new(Store.Member.Id, Store.Member.Version, Store.Role.Id, 1, Id(2), null, null, "Assign scoped role");
        public IamGrant Grant(string state = "pending_approval", Guid? proposedBy = null, Guid? userId = null)
        {
            var result = new IamGrant(Id(8), Store.Member.Id, userId ?? Store.Member.UserId, Store.Role.Id, 1, Id(2),
                new Clock().UtcNow, null, state, 1, true, proposedBy ?? Id(4), null, "", "Role request");
            return result with { Checksum = IamIntegrity.GrantHash(Tenant, result) };
        }
        public ReviewIamChange Review() => new(Store.Grant!.Id, Store.Grant.Version, Store.Grant.Checksum, "Independent review");
    }
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => new(2026, 12, 8, 8, 0, 0, TimeSpan.Zero); }
    private sealed class Transactions : ITransactionRunner
    {
        public Guid CurrentTransactionId => Guid.Empty;
        public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);
        public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);
    }
    private sealed class Grants : IPermissionService
    {
        public string? Denied { get; set; }
        public Task<bool> HasAsync(PermissionKey permission, CancellationToken ct) => Task.FromResult(permission.Value != Denied);
        public Task RequireAsync(PermissionKey permission, CancellationToken ct) => permission.Value == Denied ? Task.FromException(new ErpException(PlatformErrors.Forbidden(permission.Value))) : Task.CompletedTask;
        public Task<IReadOnlyCollection<string>> GetEffectiveAsync(CancellationToken ct) => Task.FromResult<IReadOnlyCollection<string>>([]);
    }
    private sealed class Sink : IAuditWriter, IOutboxWriter
    {
        public List<AuditEntry> Audits { get; } = [];
        public List<IntegrationEvent> Outbox { get; } = [];
        public Task WriteAsync(AuditEntry entry, CancellationToken ct) { Audits.Add(entry); return Task.CompletedTask; }
        public Task<Guid> AppendAsync(IntegrationEvent integrationEvent, CancellationToken ct) { Outbox.Add(integrationEvent); return Task.FromResult(Guid.NewGuid()); }
    }
    private sealed class SessionStore : ITenantSessionStore
    {
        public TenantSession Row { get; set; } = new(Id(80), Id(5), Id(6), "Synthetic member", new Clock().UtcNow,
            new Clock().UtcNow, new Clock().UtcNow.AddMinutes(30), new Clock().UtcNow.AddHours(10), "active", 1, false, null, null, null);
        public Guid? FilterOwner { get; private set; }
        public int Writes { get; private set; }
        public Task<IReadOnlyList<TenantSession>> ListAsync(Guid? owner, Guid? after, int limit, Guid current, CancellationToken ct)
        {
            FilterOwner = owner;
            return Task.FromResult<IReadOnlyList<TenantSession>>(owner is null || owner == Row.UserId ? [Row] : []);
        }
        public Task<TenantSession?> GetAsync(Guid id, Guid current, CancellationToken ct) => Task.FromResult<TenantSession?>(id == Row.Id ? Row : null);
        public Task RevokeAsync(TenantSession session, string reason, CancellationToken ct)
        {
            Row = session with { State = "revoked", Version = session.Version + 1, RevokedReason = reason }; Writes++;
            return Task.CompletedTask;
        }
    }

    private sealed class Store : IIamAdministrationStore
    {
        public IamRole Role { get; set; } = new(Id(7), "OPS", "Operations", 1, 1, 1, "active", [IamPermissions.RoleEdit.Value]);
        public IamMember Member { get; set; } = new(Id(6), Id(5), "Synthetic member", "active", new Clock().UtcNow.AddDays(-1), null);
        public IamGrant? Grant { get; set; }
        public IamRoleChange? Change { get; set; }
        public int Writes { get; private set; }
        public int Applied { get; private set; }
        public bool HasRole { get; set; }
        public Task LockPolicyAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<IamRole?> GetRoleAsync(Guid id, CancellationToken ct) => Task.FromResult<IamRole?>(Role.Id == id ? Role : null);
        public Task<IamRoleChange?> GetRoleChangeAsync(Guid id, CancellationToken ct) => Task.FromResult(Change);
        public Task<IamMember?> GetMemberAsync(Guid id, CancellationToken ct) => Task.FromResult<IamMember?>(Member.Id == id ? Member : null);
        public Task<bool> CompanyExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Id(2));
        public Task<bool> UserHasRoleAsync(Guid user, Guid role, CancellationToken ct) => Task.FromResult(HasRole);
        public Task<bool> GrantOverlapsAsync(IamGrant grant, CancellationToken ct) => Task.FromResult(false);
        public Task<IReadOnlyList<IamConflict>> FindConflictsAsync(Guid? role, IReadOnlyList<string> keys, IamGrant? grant, IReadOnlyList<SodRule> rules, CancellationToken ct) => Task.FromResult<IReadOnlyList<IamConflict>>([]);
        public Task<IamGrant?> GetGrantAsync(Guid id, CancellationToken ct) => Task.FromResult(Grant?.Id == id ? Grant : null);
        public Task InsertGrantAsync(IamGrant grant, CancellationToken ct) { Grant = grant; Writes++; return Task.CompletedTask; }
        public Task SetGrantStateAsync(IamGrant grant, string state, Guid? approver, string reason, CancellationToken ct) { Grant = grant with { State = state, ApprovedBy = approver ?? grant.ApprovedBy, Version = grant.Version + 1 }; Writes++; return Task.CompletedTask; }
        public Task<int> RevokeMemberGrantsAsync(Guid id, string reason, CancellationToken ct)
        {
            if (Grant is not { State: "active" or "pending_approval" } current) return Task.FromResult(0);
            Grant = current with { State = "revoked", Version = current.Version + 1 }; Writes++; return Task.FromResult(1);
        }
        public Task SetMemberStateAsync(IamMember member, string state, string reason, CancellationToken ct)
        {
            if (Grant?.State is "active" or "pending_approval") throw new InvalidOperationException("Revoke must precede member state transition.");
            Member = member with { State = state, Version = member.Version + 1 }; Writes++; return Task.CompletedTask;
        }
        public Task CreateRoleAsync(IamRole role, CancellationToken ct) { Role = role; Writes++; return Task.CompletedTask; }
        public Task InsertRoleChangeAsync(IamRoleChange change, CancellationToken ct) { Change = change; Role = Role with { LastRevision = change.Revision, Version = Role.Version + 1 }; Writes++; return Task.CompletedTask; }
        public Task ApplyRoleChangeAsync(IamRoleChange change, CancellationToken ct) { Change = change with { Status = "active" }; Role = Role with { Permissions = change.Permissions, PolicyVersion = change.Revision, Version = Role.Version + 1 }; Applied++; Writes++; return Task.CompletedTask; }
        public Task RetireRoleAsync(IamRole role, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamRole>> ListRolesAsync(string? after, int limit, CancellationToken ct) => Task.FromResult<IReadOnlyList<IamRole>>([Role]);
        public Task<IReadOnlyList<IamRoleChange>> ListRoleChangesAsync(Guid id, long? before, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamMember>> ListMembersAsync(Guid? after, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamGrant>> ListGrantsAsync(Guid? after, int limit, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class NoIdempotencyIo : IIdempotencyService
    {
        public Task<ClaimOutcome> ClaimAsync(IdempotencyRequest request, CancellationToken ct) => throw new NotSupportedException();
        public Task LockOwnedAsync(IdempotencyRequest request, Guid token, CancellationToken ct) => throw new NotSupportedException();
        public Task CompleteAsync(IdempotencyRequest request, Guid token, IdempotencyResult result, CancellationToken ct) => throw new NotSupportedException();
        public Task FailAsync(IdempotencyRequest request, Guid token, ErpError error, CancellationToken ct) => throw new NotSupportedException();
        public Task ReleaseAsync(IdempotencyRequest request, Guid token, CancellationToken ct) => throw new NotSupportedException();
    }
}
