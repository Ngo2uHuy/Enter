using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;

namespace Erp.Configuration.Checks;

/// <summary>Deferred IAM-01 auth-policy &amp; step-up policy cases, chỉ compile trong coding và chạy tại WP-10.</summary>
[Capability("IAM-01")]
[Capability("CFG-07")]
internal static class AuthPolicyChecks
{
    public static async Task RunAsync()
    {
        var guardrail = new Fixture();
        await Reject(() => guardrail.Admin.SaveAsync(new(1, false, false, 15, 30, 10, "Disable admin MFA"), Id(99), default), "platform.validation.failed");
        await Reject(() => guardrail.Admin.SaveAsync(new(1, true, false, 31, 30, 10, "Step-up too long"), Id(99), default), "platform.validation.failed");
        await Reject(() => guardrail.Admin.SaveAsync(new(1, true, false, 15, 120, 1, "Idle > absolute"), Id(99), default), "platform.validation.failed");

        var noStepUp = new Fixture();
        noStepUp.Sessions.AuthState = new(Id(99), false, null, new Clock().UtcNow);
        await Reject(() => noStepUp.Admin.SaveAsync(new(1, true, true, 10, 20, 8, "Tighten"), Id(99), default), "iam.step_up.required");
        noStepUp.Sessions.AuthState = new(Id(99), true, new Clock().UtcNow.AddMinutes(-16), new Clock().UtcNow.AddMinutes(-16));
        await Reject(() => noStepUp.Admin.SaveAsync(new(1, true, true, 10, 20, 8, "Expired step-up"), Id(99), default), "iam.step_up.required");

        var tighten = new Fixture();
        var applied = await tighten.Admin.SaveAsync(new(1, true, true, 10, 20, 8, "Require MFA for all users"), Id(99), default);
        Assert(!applied.Change.RequiresApproval && applied.Change.Status == "active" && applied.Policy.RequireMfaAllUsers && applied.Policy.StepUpMaxAgeMinutes == 10, "Tightening must apply immediately with step-up.");
        Assert(tighten.Events.Audits.Single().CapabilityId == "IAM-01", "Auth policy audit must use IAM-01.");

        var relax = new Fixture();
        relax.Store.Policy = applied.Policy;
        var proposed = await relax.Admin.SaveAsync(new(applied.Policy.Version, true, false, 15, 30, 10, "Relax MFA policy"), Id(99), default);
        Assert(proposed.Change.RequiresApproval && proposed.Change.Status == "pending_approval" && relax.Store.Policy.RequireMfaAllUsers, "Relaxing auth policy must enter pending_approval (SOD-12).");

        await Reject(() => relax.Admin.ApproveAsync(new(proposed.Change.Id, relax.Store.Policy.Version, proposed.Change.Checksum, "Self approve"), Id(99), default), "iam.approval.independent_required");

        var reviewer = new Fixture(actor: Id(4));
        reviewer.Store.Policy = relax.Store.Policy;
        reviewer.Store.Change = proposed.Change;
        var approved = await reviewer.Admin.ApproveAsync(new(proposed.Change.Id, reviewer.Store.Policy.Version, proposed.Change.Checksum, "Independent approval"), Id(99), default);
        Assert(approved.Change.Status == "active" && !approved.Policy.RequireMfaAllUsers && approved.Change.ApprovedBy == Id(4), "Independent reviewer with step-up must activate relaxation.");
    }

    private static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static async Task Reject(Func<Task> action, string code)
    {
        try { await action().ConfigureAwait(false); }
        catch (ErpException exception) when (exception.Error.Code == code) { return; }
        throw new InvalidOperationException("Expected auth policy rejection: " + code);
    }
    private static Guid Id(int value) => Guid.Parse("00000000-0000-0000-0000-" + value.ToString("D12", System.Globalization.CultureInfo.InvariantCulture));

    private sealed class Fixture
    {
        public Guid Tenant => Id(1);
        public Guid Actor { get; }
        public PolicyStore Store { get; } = new();
        public SessionStub Sessions { get; } = new();
        public PermStub Permissions { get; } = new();
        public IdempotencyContext Context { get; } = new();
        public Sink Events { get; } = new();
        public AuthPolicyAdministration Admin { get; }
        public Fixture(Guid? actor = null)
        {
            Actor = actor ?? Id(3);
            var accessor = new ExecutionScopeAccessor();
            accessor.Set(ExecutionScope.ForTenant(new(Tenant), new(Actor), "auth-policy-check"));
            var clock = new Clock();
            var stepUp = new StepUpVerifier(Store, Sessions, accessor, clock);
            Admin = new(new Transactions(), Store, new IamStub(), Permissions, stepUp, accessor, new UuidV7Generator(clock), Events, Events, new(Context, new NoIdem()));
        }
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
        public Task<bool> HasAsync(PermissionKey permission, CancellationToken ct) => Task.FromResult(true);
        public Task RequireAsync(PermissionKey permission, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyCollection<string>> GetEffectiveAsync(CancellationToken ct) => Task.FromResult<IReadOnlyCollection<string>>([]);
    }
    private sealed class Sink : IAuditWriter, IOutboxWriter
    {
        public List<AuditEntry> Audits { get; } = [];
        public List<IntegrationEvent> Outbox { get; } = [];
        public Task WriteAsync(AuditEntry entry, CancellationToken ct) { Audits.Add(entry); return Task.CompletedTask; }
        public Task<Guid> AppendAsync(IntegrationEvent integrationEvent, CancellationToken ct) { Outbox.Add(integrationEvent); return Task.FromResult(Guid.NewGuid()); }
    }
    private sealed class PolicyStore : IAuthPolicyStore
    {
        public AuthPolicy Policy { get; set; } = AuthPolicy.Default;
        public AuthPolicyChange? Change { get; set; }
        public Task<AuthPolicy> GetPolicyAsync(CancellationToken ct) => Task.FromResult(Policy);
        public Task<IReadOnlyList<AuthPolicyChange>> ListChangesAsync(long? before, int limit, CancellationToken ct) => Task.FromResult<IReadOnlyList<AuthPolicyChange>>(Change is null ? [] : [Change]);
        public Task<AuthPolicyChange?> GetChangeAsync(Guid id, CancellationToken ct) => Task.FromResult<AuthPolicyChange?>(Change?.Id == id ? Change : null);
        public Task InsertChangeAsync(AuthPolicy current, AuthPolicyChange change, CancellationToken ct) { Change = change; Policy = current with { LastRevision = change.Revision, Version = current.Version + 1 }; return Task.CompletedTask; }
        public Task ApplyChangeAsync(AuthPolicy current, AuthPolicyChange change, CancellationToken ct)
        {
            Change = change with { Status = "active", ApprovedBy = change.RequiresApproval ? Id(4) : null };
            Policy = new AuthPolicy(change.RequireMfaAdminFinance, change.RequireMfaAllUsers, change.StepUpMaxAgeMinutes, change.SessionIdleMinutes, change.SessionAbsoluteHours, change.Revision, change.Revision, Policy.Version + 1);
            return Task.CompletedTask;
        }
    }
    private sealed class SessionStub : ISessionRegistry
    {
        public SessionAuthState? AuthState { get; set; } = new(Id(99), true, new Clock().UtcNow.AddMinutes(-2), new Clock().UtcNow.AddMinutes(-2));
        public Task<IssuedSession> RegisterAsync(AuthenticatedPrincipal p, SessionLifetime l, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> ValidateAsync(AuthenticatedPrincipal p, string s, bool t, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> RecordStepUpAsync(AuthenticatedPrincipal p, string s, CancellationToken ct) => throw new NotSupportedException();
        public Task RevokeCurrentAsync(AuthenticatedPrincipal p, string s, CancellationToken ct) => throw new NotSupportedException();
        public Task<BackchannelLogoutResult> RevokeFromBackchannelAsync(BackchannelLogoutCommand c, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> UseTenantAsync(AuthenticatedPrincipal p, Guid t, Guid u, bool touch, CancellationToken ct) => throw new NotSupportedException();
        public Task<SessionAuthState?> GetAuthStateAsync(Guid sessionId, Guid userId, CancellationToken ct) => Task.FromResult(AuthState);
    }
    private sealed class IamStub : IIamAdministrationStore
    {
        public Task LockPolicyAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<IamRole>> ListRolesAsync(string? after, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<IamRole?> GetRoleAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamRoleChange>> ListRoleChangesAsync(Guid id, long? before, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<IamRoleChange?> GetRoleChangeAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task CreateRoleAsync(IamRole role, CancellationToken ct) => throw new NotSupportedException();
        public Task InsertRoleChangeAsync(IamRoleChange change, CancellationToken ct) => throw new NotSupportedException();
        public Task ApplyRoleChangeAsync(IamRoleChange change, CancellationToken ct) => throw new NotSupportedException();
        public Task RetireRoleAsync(IamRole role, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> UserHasRoleAsync(Guid userId, Guid roleId, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamConflict>> FindConflictsAsync(Guid? role, IReadOnlyList<string> keys, IamGrant? grant, IReadOnlyList<SodRule> rules, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamMember>> ListMembersAsync(Guid? after, int limit, CancellationToken ct) => throw new NotSupportedException();
        public Task<IamMember?> GetMemberAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> RevokeMemberGrantsAsync(Guid membershipId, string reason, CancellationToken ct) => throw new NotSupportedException();
        public Task SetMemberStateAsync(IamMember member, string state, string reason, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> CompanyExistsAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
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
