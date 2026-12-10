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

/// <summary>Deferred IAM-02 invitation/recovery policy cases, chỉ compile trong coding và chạy tại WP-10.</summary>
[Capability("IAM-02")]
[Capability("IAM-03")]
[Capability("IAM-06")]
[Capability("FND-05")]
internal static class InvitationPolicyChecks
{
    public static async Task RunAsync()
    {
        var fx = new Fixture();
        var created = await fx.Admin.CreateAsync(new("User@Example.com", "New Member", null, null, fx.Iam.Role.Id, 1, Id(2), null, null, 72, "Onboard accountant"), default);
        Assert(created.Token is { Length: 64 } && created.Invitation.RecipientEmail == "user@example.com", "Create must return one-time token and normalize email.");
        Assert(created.Invitation.InitialRequiresApproval && fx.Store.LastTokenHash == InvitationIntegrity.HashToken(created.Token!), "DB must store SHA-256 hash, not plaintext token, and flag sensitive role.");
        Assert(fx.Events.Audits.Single().CapabilityId == "IAM-02", "Invitation audit must use IAM-02.");

        fx.Context.SetReplay(new("iam.invitation.create", "key", "hash"), new(201, "iam.invitation", created.Invitation.Id, 1, null, null, null, null));
        var replayed = await fx.Admin.CreateAsync(new("User@Example.com", "New Member", null, null, fx.Iam.Role.Id, 1, Id(2), null, null, 72, "Onboard accountant"), default);
        Assert(replayed.Token is null && replayed.AcceptPath is null && fx.Store.Writes == 1, "Replay must never re-issue plaintext token or duplicate write.");

        var dup = new Fixture();
        dup.Store.Duplicate = true;
        await Reject(() => dup.Admin.CreateAsync(new("dup@example.com", null, null, null, null, null, null, null, null, 24, "Invite"), default), "iam.invitation.duplicate");

        var noGrantPerm = new Fixture();
        noGrantPerm.Permissions.Denied = IamPermissions.GrantAssign.Value;
        await Reject(() => noGrantPerm.Admin.CreateAsync(new("a@example.com", null, null, null, noGrantPerm.Iam.Role.Id, 1, Id(2), null, null, 24, "Invite"), default), "platform.authorization.forbidden");

        var badExpiry = new Fixture();
        await Reject(() => badExpiry.Admin.CreateAsync(new("a@example.com", null, null, null, null, null, null, null, null, 169, "Invite"), default), "platform.validation.failed");

        var selfInvite = new Fixture();
        selfInvite.Store.Emails[selfInvite.Actor] = "admin@example.com";
        await Reject(() => selfInvite.Admin.CreateAsync(new("ADMIN@example.com", null, null, null, null, null, null, null, null, 24, "Self"), default), "iam.invitation.self_invite");

        var recoveryMismatch = new Fixture();
        recoveryMismatch.Iam.Member = recoveryMismatch.Iam.Member with { State = "locked" };
        recoveryMismatch.Store.Emails[recoveryMismatch.Iam.Member.UserId] = "member@example.com";
        await Reject(() => recoveryMismatch.Admin.CreateAsync(new("other@example.com", null, recoveryMismatch.Iam.Member.Id, 1, null, null, null, null, null, 24, "Recover"), default), "platform.validation.failed");

        var recoveryOk = new Fixture();
        recoveryOk.Iam.Member = recoveryOk.Iam.Member with { State = "ended" };
        recoveryOk.Store.Emails[recoveryOk.Iam.Member.UserId] = "member@example.com";
        var recoveredInv = await recoveryOk.Admin.CreateAsync(new("member@example.com", null, recoveryOk.Iam.Member.Id, 1, null, null, null, null, null, 24, "Recover member"), default);
        Assert(recoveredInv.Invitation.TargetUserId == recoveryOk.Iam.Member.UserId, "Recovery invite must bind target_user_id.");

        var revoke = new Fixture();
        revoke.Store.Row = created.Invitation;
        await Reject(() => revoke.Admin.RevokeAsync(new(created.Invitation.Id, 99, created.Invitation.Checksum, "Cancel"), default), "platform.concurrency.version_mismatch");
        var revoked = await revoke.Admin.RevokeAsync(new(created.Invitation.Id, 1, created.Invitation.Checksum, "Cancel"), default);
        Assert(revoked.Status == "revoked" && revoke.Events.Audits.Single().CapabilityId == "IAM-02", "Revoke must transition pending invitation and audit IAM-02.");

        await AcceptanceCasesAsync(created.Invitation, created.Token!).ConfigureAwait(false);
    }

    private static async Task AcceptanceCasesAsync(IamInvitation sensitiveInv, string token)
    {
        var unverified = new Fixture();
        await Reject(() => unverified.Acceptance.AcceptAsync(new("https://idp", "sub-1", "User", null, "user@example.com", false), token, "c1", default), "iam.invitation.verified_email_required");

        var wrongEmail = new Fixture();
        wrongEmail.AcceptStore.Context = wrongEmail.AcceptContext(sensitiveInv, email: "other@example.com");
        await Reject(() => wrongEmail.Acceptance.AcceptAsync(new("https://idp", "sub-1", "User", null, "other@example.com", true), token, "c2", default), "iam.invitation.recipient_mismatch");

        var expired = new Fixture();
        var expInv = sensitiveInv with { ExpiresAt = new Clock().UtcNow.AddMinutes(-1) };
        expInv = expInv with { Checksum = InvitationIntegrity.InvitationHash(expired.Tenant, expInv) };
        expired.AcceptStore.Context = expired.AcceptContext(expInv);
        await Reject(() => expired.Acceptance.AcceptAsync(new("https://idp", "sub-1", "User", null, "user@example.com", true), token, "c3", default), "iam.invitation.expired");

        var selfAccept = new Fixture();
        selfAccept.AcceptStore.Context = selfAccept.AcceptContext(sensitiveInv, userId: sensitiveInv.InvitedBy);
        await Reject(() => selfAccept.Acceptance.AcceptAsync(new("https://idp", "sub-admin", "Admin", null, "user@example.com", true), token, "c4", default), "iam.invitation.self_accept");

        var sod15 = new Fixture();
        sod15.AcceptStore.Context = sod15.AcceptContext(sensitiveInv);
        var resSensitive = await sod15.Acceptance.AcceptAsync(new("https://idp", "sub-1", "User", null, "user@example.com", true), token, "c5", default);
        Assert(resSensitive.InitialGrantState == "pending_approval" && resSensitive.InitialGrantNote == "pending_independent_approval", "Sensitive initial role must enter pending_approval (SOD-15).");

        var changedPolicy = new Fixture();
        changedPolicy.AcceptStore.Context = changedPolicy.AcceptContext(sensitiveInv, role: changedPolicy.Iam.Role with { PolicyVersion = 2 });
        var resChanged = await changedPolicy.Acceptance.AcceptAsync(new("https://idp", "sub-1", "User", null, "user@example.com", true), token, "c6", default);
        Assert(resChanged.InitialGrantId is null && resChanged.InitialGrantNote == "skipped_policy_changed", "Changed role policy must not silently grant updated permissions.");

        var recover = new Fixture();
        var recInv = sensitiveInv with { TargetUserId = Id(5), InitialRoleId = null, InitialRolePolicyVersion = null, InitialCompanyId = null, InitialRequiresApproval = false };
        recInv = recInv with { Checksum = InvitationIntegrity.InvitationHash(recover.Tenant, recInv) };
        recover.AcceptStore.Context = recover.AcceptContext(recInv, userId: Id(5), existing: recover.Iam.Member with { State = "locked" });
        var resRecovered = await recover.Acceptance.AcceptAsync(new("https://idp", "sub-5", "Recovered", null, "user@example.com", true), token, "c7", default);
        Assert(resRecovered.Recovered && resRecovered.MembershipId == recover.Iam.Member.Id && resRecovered.InitialGrantId is null, "Recovery must reactivate cleanly without reviving revoked grants.");
    }

    private static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static async Task Reject(Func<Task> action, string code)
    {
        try { await action().ConfigureAwait(false); }
        catch (ErpException exception) when (exception.Error.Code == code) { return; }
        throw new InvalidOperationException("Expected invitation rejection: " + code);
    }
    private static Guid Id(int value) => Guid.Parse("00000000-0000-0000-0000-" + value.ToString("D12", System.Globalization.CultureInfo.InvariantCulture));

    private sealed class Fixture
    {
        public Guid Tenant => Id(1);
        public Guid Actor => Id(3);
        public InvStore Store { get; } = new();
        public AcceptStoreStub AcceptStore { get; } = new();
        public IamStub Iam { get; } = new();
        public PermStub Permissions { get; } = new();
        public IdempotencyContext Context { get; } = new();
        public Sink Events { get; } = new();
        public InvitationAdministration Admin { get; }
        public InvitationAcceptance Acceptance { get; }
        public Fixture()
        {
            var accessor = new ExecutionScopeAccessor();
            accessor.Set(ExecutionScope.ForTenant(new(Tenant), new(Actor), "inv-check"));
            var clock = new Clock();
            var catalog = new PermissionCatalog([new IamPermissionModule(), new ConfigPermissionModule()]);
            Admin = new(new Transactions(), Store, Iam, Permissions, catalog, accessor, clock, new UuidV7Generator(clock), Events, Events, new(Context, new NoIdem()));
            Acceptance = new(AcceptStore, catalog, clock, new UuidV7Generator(clock));
        }
        public InvitationAcceptanceContext AcceptContext(IamInvitation inv, Guid? userId = null, string? email = null, IamMember? existing = null, IamRole? role = null)
            => new(Tenant, userId ?? Id(9), "active", email ?? inv.RecipientEmail, "Synthetic Tenant", inv, existing, role ?? Iam.Role, true);
    }

    private sealed class Clock : IClock { public DateTimeOffset UtcNow => new(2026, 12, 8, 8, 0, 0, TimeSpan.Zero); }
    private sealed class Transactions : ITransactionRunner
    {
        public Guid CurrentTransactionId => Guid.Empty;
        public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);
        public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);
    }
    private sealed class PermStub : IPermissionService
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
    private sealed class InvStore : IInvitationStore
    {
        public IamInvitation? Row { get; set; }
        public string? LastTokenHash { get; private set; }
        public bool Duplicate { get; set; }
        public int Writes { get; private set; }
        public Dictionary<Guid, string> Emails { get; } = [];
        public Task<IReadOnlyList<IamInvitation>> ListAsync(Guid? after, int limit, CancellationToken ct) => Task.FromResult<IReadOnlyList<IamInvitation>>(Row is null ? [] : [Row]);
        public Task<IamInvitation?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult<IamInvitation?>(Row?.Id == id ? Row : null);
        public Task<bool> HasPendingForEmailAsync(string normalizedEmail, CancellationToken ct) => Task.FromResult(Duplicate);
        public Task<IamMember?> FindMemberByEmailOrUserAsync(string normalizedEmail, Guid? userId, CancellationToken ct) => Task.FromResult<IamMember?>(null);
        public Task<string?> GetUserEmailAsync(Guid userId, CancellationToken ct) => Task.FromResult(Emails.TryGetValue(userId, out var email) ? email : null);
        public Task InsertAsync(IamInvitation invitation, string tokenHash, CancellationToken ct) { Row = invitation; LastTokenHash = tokenHash; Writes++; return Task.CompletedTask; }
        public Task RevokeAsync(IamInvitation invitation, string reason, CancellationToken ct) { Row = invitation with { Status = "revoked", Version = invitation.Version + 1, RevokedReason = reason }; Writes++; return Task.CompletedTask; }
    }
    private sealed class AcceptStoreStub : IInvitationAcceptanceStore
    {
        public InvitationAcceptanceContext? Context { get; set; }
        public Task<InvitationPreview?> PreviewAsync(AuthenticatedPrincipal principal, string tokenHash, string correlationId, CancellationToken ct) => Task.FromResult<InvitationPreview?>(null);
        public async Task<AcceptedInvitation> AcceptAsync(AuthenticatedPrincipal principal, string tokenHash, string correlationId, Func<InvitationAcceptanceContext, CancellationToken, Task<InvitationAcceptPlan>> planAcceptance, CancellationToken ct)
        {
            var ctx = Context ?? throw new ErpException(PlatformErrors.NotFound("invitation"));
            var plan = await planAcceptance(ctx, ct).ConfigureAwait(false);
            return new AcceptedInvitation(ctx.TenantId, ctx.TenantName, plan.MembershipId, "active", plan.IsRecovery, plan.InitialGrant?.Id, plan.InitialGrant?.State, plan.InitialGrantNote);
        }
    }
    private sealed class IamStub : IIamAdministrationStore
    {
        public IamRole Role { get; set; } = new(Id(7), "OPS", "Operations", 1, 1, 1, "active", [IamPermissions.RoleEdit.Value]);
        public IamMember Member { get; set; } = new(Id(6), Id(5), "Synthetic member", "active", new Clock().UtcNow.AddDays(-1), null);
        public Task LockPolicyAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<IamRole?> GetRoleAsync(Guid id, CancellationToken ct) => Task.FromResult<IamRole?>(Role.Id == id ? Role : null);
        public Task<IamMember?> GetMemberAsync(Guid id, CancellationToken ct) => Task.FromResult<IamMember?>(Member.Id == id ? Member : null);
        public Task<bool> CompanyExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Id(2));
        public Task<IReadOnlyList<IamConflict>> FindConflictsAsync(Guid? role, IReadOnlyList<string> keys, IamGrant? grant, IReadOnlyList<SodRule> rules, CancellationToken ct) => Task.FromResult<IReadOnlyList<IamConflict>>([]);
        public Task<IReadOnlyList<IamRole>> ListRolesAsync(string? after, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamRoleChange>> ListRoleChangesAsync(Guid id, long? before, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<IamRoleChange?> GetRoleChangeAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task CreateRoleAsync(IamRole role, CancellationToken ct) => throw new NotSupportedException();
        public Task InsertRoleChangeAsync(IamRoleChange change, CancellationToken ct) => throw new NotSupportedException();
        public Task ApplyRoleChangeAsync(IamRoleChange change, CancellationToken ct) => throw new NotSupportedException();
        public Task RetireRoleAsync(IamRole role, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> UserHasRoleAsync(Guid userId, Guid roleId, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamMember>> ListMembersAsync(Guid? after, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> RevokeMemberGrantsAsync(Guid membershipId, string reason, CancellationToken ct) => throw new NotSupportedException();
        public Task SetMemberStateAsync(IamMember member, string state, string reason, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamGrant>> ListGrantsAsync(Guid? after, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<IamGrant?> GetGrantAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> GrantOverlapsAsync(IamGrant grant, CancellationToken ct) => throw new NotSupportedException();
        public Task InsertGrantAsync(IamGrant grant, CancellationToken ct) => throw new NotSupportedException();
        public Task SetGrantStateAsync(IamGrant grant, string state, Guid? approvedBy, string reason, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class NoIdem : IIdempotencyService
    {
        public Task<ClaimOutcome> ClaimAsync(IdempotencyRequest request, CancellationToken ct) => throw new NotSupportedException();
        public Task LockOwnedAsync(IdempotencyRequest request, Guid token, CancellationToken ct) => throw new NotSupportedException();
        public Task CompleteAsync(IdempotencyRequest request, Guid token, IdempotencyResult result, CancellationToken ct) => throw new NotSupportedException();
        public Task FailAsync(IdempotencyRequest request, Guid token, ErpError error, CancellationToken ct) => throw new NotSupportedException();
        public Task ReleaseAsync(IdempotencyRequest request, Guid token, CancellationToken ct) => throw new NotSupportedException();
    }
}
