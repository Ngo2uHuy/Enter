using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Configuration.Checks;

/// <summary>Deferred IAM-04/05/06 &amp; GRC-02 policy checks, chỉ compile trong coding và chạy tại WP-10.</summary>
[Capability("IAM-04")]
[Capability("IAM-05")]
[Capability("IAM-06")]
[Capability("GRC-02")]
internal static class GovernancePolicyChecks
{
    public static async Task RunAsync()
    {
        Assert(GovernanceCatalogs.BaselineSodRules.Count == 16, "Baseline must contain all 16 SOD rules.");
        var fx = new Fixture();
        Assert(fx.Masking.Mask("012345678901", "last4") == "••••8901" && fx.Masking.Mask("50000000", "full") == "••••••", "Deterministic field masking must hide PII/salary.");
        await Reject(() => fx.Masking.SaveAsync(new("hr.salary.amount", "none", 1, "Disable"), Id(99), default), "platform.validation.failed");
        fx.StepUp.Fail = true;
        await Reject(() => fx.Masking.SaveAsync(new("hr.salary.amount", "last4", 1, "Weaken"), Id(99), default), "iam.step_up.required");
        fx.StepUp.Fail = false;
        var weakened = await fx.Masking.SaveAsync(new("hr.salary.amount", "last4", 1, "Show last4"), Id(99), default);
        Assert(weakened.MaskStrategy == "last4" && weakened.Version == 2, "Step-up verified masking update must succeed.");

        await Reject(() => fx.SodRules.SaveRuleAsync(new("SOD-03", "warn", true, 1, "Downgrade CC"), Id(99), default), "iam.sod.hard_block_immutable");
        await Reject(() => fx.SodRules.SaveRuleAsync(new("SOD-06", "block", false, 1, "Disable CC"), Id(99), default), "iam.sod.hard_block_immutable");
        var tightened = await fx.SodRules.SaveRuleAsync(new("SOD-02", "block", true, 1, "Tighten CB"), Id(99), default);
        Assert(tightened.Enforcement == "block" && tightened.Enabled, "Tenant may tighten a CB rule to block.");

        await Reject(() => fx.Exceptions.CreateAsync(new("SOD-03", Id(6), Id(2), "Weekly review", "Need bypass", null, 30), default), "grc.sod_exception.hard_block_forbidden");
        await Reject(() => fx.Exceptions.CreateAsync(new("SOD-02", Id(6), Id(2), "Weekly review", "Too long", null, 91), default), "platform.validation.failed");
        var exc = await fx.Exceptions.CreateAsync(new("SOD-02", Id(6), Id(2), "Owner reconciles weekly", "Small team", null, 30), default);
        Assert(exc.Status == "pending_approval", "CB exception must await independent risk owner approval.");
        await Reject(() => fx.Exceptions.ReviewAsync(new(exc.Id, 1, exc.Checksum, "Self approve"), false, Id(99), default), "grc.sod_exception.independent_required");

        var reviewer = new Fixture(actor: Id(4));
        reviewer.Store.Exception = exc;
        var approved = await reviewer.Exceptions.ReviewAsync(new(exc.Id, 1, exc.Checksum, "Risk owner sign-off"), false, Id(99), default);
        Assert(approved.Status == "approved" && approved.ApprovedBy == Id(4), "Independent risk owner must approve CB exception.");
    }

    private static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static async Task Reject(Func<Task> action, string code)
    {
        try { await action().ConfigureAwait(false); }
        catch (ErpException exception) when (exception.Error.Code == code) { return; }
        throw new InvalidOperationException("Expected governance rejection: " + code);
    }
    private static Guid Id(int value) => Guid.Parse("00000000-0000-0000-0000-" + value.ToString("D12", System.Globalization.CultureInfo.InvariantCulture));

    private sealed class Fixture
    {
        public GovStore Store { get; } = new();
        public StepUpStub StepUp { get; } = new();
        public FieldMaskingAdministration Masking { get; }
        public SodRuleAdministration SodRules { get; }
        public SodExceptionAdministration Exceptions { get; }
        public Fixture(Guid? actor = null)
        {
            var accessor = new ExecutionScopeAccessor();
            accessor.Set(ExecutionScope.ForTenant(new(Id(1)), new(actor ?? Id(3)), "gov-check"));
            var clock = new Clock();
            var ids = new UuidV7Generator(clock);
            var tx = new Transactions();
            var perm = new PermStub();
            var iam = new IamStub();
            var audit = new AuditStub();
            var idem = new IdempotencyCompletion(new IdempotencyContext(), new NoIdem());
            Masking = new(tx, Store, perm, StepUp, accessor, audit, idem);
            SodRules = new(tx, Store, iam, perm, StepUp, accessor, audit, idem);
            Exceptions = new(tx, Store, iam, perm, StepUp, accessor, clock, ids, audit, idem);
        }
    }

    private sealed class Clock : IClock { public DateTimeOffset UtcNow => new(2026, 12, 8, 8, 0, 0, TimeSpan.Zero); }
    private sealed class Transactions : ITransactionRunner { public Guid CurrentTransactionId => Guid.Empty; public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => w(ct); public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => w(ct); }
    private sealed class PermStub : IPermissionService { public Task<bool> HasAsync(PermissionKey p, CancellationToken ct) => Task.FromResult(true); public Task RequireAsync(PermissionKey p, CancellationToken ct) => Task.CompletedTask; public Task<IReadOnlyCollection<string>> GetEffectiveAsync(CancellationToken ct) => Task.FromResult<IReadOnlyCollection<string>>([]); }
    private sealed class AuditStub : IAuditWriter { public Task WriteAsync(AuditEntry e, CancellationToken ct) => Task.CompletedTask; }
    private sealed class NoIdem : IIdempotencyService { public Task<ClaimOutcome> ClaimAsync(IdempotencyRequest r, CancellationToken ct) => throw new NotSupportedException(); public Task LockOwnedAsync(IdempotencyRequest r, Guid t, CancellationToken ct) => throw new NotSupportedException(); public Task CompleteAsync(IdempotencyRequest r, Guid t, IdempotencyResult res, CancellationToken ct) => throw new NotSupportedException(); public Task FailAsync(IdempotencyRequest r, Guid t, ErpError e, CancellationToken ct) => throw new NotSupportedException(); public Task ReleaseAsync(IdempotencyRequest r, Guid t, CancellationToken ct) => throw new NotSupportedException(); }
    private sealed class StepUpStub : IStepUpVerifier
    {
        public bool Fail { get; set; }
        public Task<AuthPolicy> GetEffectivePolicyAsync(CancellationToken ct) => Task.FromResult(AuthPolicy.Default);
        public Task RequireMfaAsync(Guid id, CancellationToken ct) => Fail ? Task.FromException(new ErpException(new ErpError("iam.mfa.required", ErrorKind.Forbidden, "MFA"))) : Task.CompletedTask;
        public Task RequireStepUpAsync(Guid id, string act, CancellationToken ct) => Fail ? Task.FromException(new ErpException(new ErpError("iam.step_up.required", ErrorKind.Forbidden, "Step-up"))) : Task.CompletedTask;
    }
    private sealed class GovStore : IGovernanceStore
    {
        private readonly Dictionary<string, FieldMaskingRule> _fields = [];
        private readonly Dictionary<string, (string Enf, bool En, long Ver)> _sods = [];
        public SodExceptionRecord? Exception { get; set; }
        public Task<IReadOnlyList<DataScopeGrant>> ListDataScopesAsync(Guid? m, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<DataScopeGrant>>([]);
        public Task<DataScopeGrant?> GetDataScopeAsync(Guid id, CancellationToken ct) => Task.FromResult<DataScopeGrant?>(null);
        public Task InsertDataScopeAsync(DataScopeGrant g, CancellationToken ct) => Task.CompletedTask;
        public Task RevokeDataScopeAsync(DataScopeGrant g, string r, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<FieldMaskingRule>> ListFieldPoliciesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<FieldMaskingRule>>(_fields.Values.ToList());
        public Task UpsertFieldPolicyAsync(FieldMaskingRule r, CancellationToken ct) { _fields[r.FieldKey] = r; return Task.CompletedTask; }
        public Task<IReadOnlyList<(string, string, bool, long)>> ListSodOverridesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<(string, string, bool, long)>>(_sods.Select(k => (k.Key, k.Value.Enf, k.Value.En, k.Value.Ver)).ToList());
        public Task UpsertSodOverrideAsync(string id, string enf, bool en, long ver, string r, CancellationToken ct) { _sods[id] = (enf, en, ver + 1); return Task.CompletedTask; }
        public Task<IReadOnlyList<SodExceptionRecord>> ListSodExceptionsAsync(Guid? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SodExceptionRecord>>(Exception is null ? [] : [Exception]);
        public Task<SodExceptionRecord?> GetSodExceptionAsync(Guid id, CancellationToken ct) => Task.FromResult<SodExceptionRecord?>(Exception?.Id == id ? Exception : null);
        public Task InsertSodExceptionAsync(SodExceptionRecord r, CancellationToken ct) { Exception = r; return Task.CompletedTask; }
        public Task SetSodExceptionStateAsync(SodExceptionRecord r, string st, Guid? app, string reason, CancellationToken ct) { Exception = r with { Status = st, ApprovedBy = app ?? r.ApprovedBy, Version = r.Version + 1 }; return Task.CompletedTask; }
    }
    private sealed class IamStub : IIamAdministrationStore
    {
        public Task LockPolicyAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<IamMember?> GetMemberAsync(Guid id, CancellationToken ct) => Task.FromResult<IamMember?>(new IamMember(id, Id(5), "Member", "active", new Clock().UtcNow.AddDays(-1), null));
        public Task<bool> CompanyExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Id(2));
        public Task<IReadOnlyList<IamRole>> ListRolesAsync(string? a, int l, CancellationToken ct) => throw new NotSupportedException();
        public Task<IamRole?> GetRoleAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamRoleChange>> ListRoleChangesAsync(Guid id, long? b, int l, CancellationToken ct) => throw new NotSupportedException();
        public Task<IamRoleChange?> GetRoleChangeAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task CreateRoleAsync(IamRole r, CancellationToken ct) => throw new NotSupportedException();
        public Task InsertRoleChangeAsync(IamRoleChange c, CancellationToken ct) => throw new NotSupportedException();
        public Task ApplyRoleChangeAsync(IamRoleChange c, CancellationToken ct) => throw new NotSupportedException();
        public Task RetireRoleAsync(IamRole r, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> UserHasRoleAsync(Guid u, Guid r, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamConflict>> FindConflictsAsync(Guid? r, IReadOnlyList<string> k, IamGrant? g, IReadOnlyList<SodRule> rules, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamMember>> ListMembersAsync(Guid? a, int l, CancellationToken ct) => throw new NotSupportedException();
        public Task<int> RevokeMemberGrantsAsync(Guid id, string r, CancellationToken ct) => throw new NotSupportedException();
        public Task SetMemberStateAsync(IamMember m, string s, string r, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<IamGrant>> ListGrantsAsync(Guid? a, int l, CancellationToken ct) => throw new NotSupportedException();
        public Task<IamGrant?> GetGrantAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> GrantOverlapsAsync(IamGrant g, CancellationToken ct) => throw new NotSupportedException();
        public Task InsertGrantAsync(IamGrant g, CancellationToken ct) => throw new NotSupportedException();
        public Task SetGrantStateAsync(IamGrant g, string s, Guid? a, string r, CancellationToken ct) => throw new NotSupportedException();
    }
}
