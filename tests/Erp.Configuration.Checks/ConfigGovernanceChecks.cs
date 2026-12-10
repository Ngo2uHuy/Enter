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
using Erp.Core.Platform.Transactions;

namespace Erp.Configuration.Checks;

/// <summary>Deferred CFG-11/CFG-13 policy checks, chỉ compile trong coding và chạy tại WP-10.</summary>
[Capability("CFG-11")]
[Capability("CFG-13")]
internal static class ConfigGovernanceChecks
{
    public static async Task RunAsync()
    {
        var comp = new Fixture(companyScope: true);
        var snap = await comp.Snapshots.CaptureAsync(new("sales_order", Id(10)), default);
        Assert(snap.SnapshotHash.Length == 64, "Policy snapshot must record SHA-256 hash.");
        await Reject(() => comp.Snapshots.MigrateInflightAsync(new("sales_order", Id(10), "posted", snap.Id, "Update posted"), default), "cfg.snapshot.posted_immutable");
        var mig = await comp.Snapshots.MigrateInflightAsync(new("sales_order", Id(10), "draft", snap.Id, "Apply new policy to draft"), default);
        Assert(mig.FromSnapshotId == snap.Id && mig.ToSnapshotId != snap.Id, "In-flight migration must bind new snapshot.");

        var ten = new Fixture(companyScope: false);
        await Reject(() => ten.Secrets.CreateAsync(new("EINVOICE", "VNPT Key", "vault", "plaintext-secret-value", "ADM", 90, null, "Add"), default), "platform.validation.failed");
        var created = await ten.Secrets.CreateAsync(new("EINVOICE", "VNPT Key", "vault", "vault://erp/vn/vnpt/v1", "ADM", 90, null, "Register vault ref"), default);
        var rotated = await ten.Secrets.RotateAsync(new(created.Id, 1, "vault://erp/vn/vnpt/v2", null, "Rotate quarterly"), default);
        Assert(rotated.KeyVersion == 2 && rotated.Version == 2, "Rotation must increment key_version.");
        await Reject(() => ten.Secrets.RequestBreakGlassRevealAsync(new(created.Id, "INC-101", 16, "Debug"), Id(99), default), "platform.validation.failed");
        ten.StepUp.Fail = true;
        await Reject(() => ten.Secrets.RequestBreakGlassRevealAsync(new(created.Id, "INC-101", 10, "Debug"), Id(99), default), "iam.step_up.required");
        ten.StepUp.Fail = false;
        var reveal = await ten.Secrets.RequestBreakGlassRevealAsync(new(created.Id, "INC-101", 10, "Emergency audit"), Id(99), default);
        Assert(reveal.VaultUri == "vault://erp/vn/vnpt/v2", "Break-glass reveal must return vault URI with step-up.");
    }

    private static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static async Task Reject(Func<Task> action, string code)
    {
        try { await action().ConfigureAwait(false); }
        catch (ErpException exception) when (exception.Error.Code == code) { return; }
        throw new InvalidOperationException("Expected CFG rejection: " + code);
    }
    private static Guid Id(int value) => Guid.Parse("00000000-0000-0000-0000-" + value.ToString("D12", System.Globalization.CultureInfo.InvariantCulture));

    private sealed class Fixture
    {
        public StepUpStub StepUp { get; } = new();
        public ConfigSnapshotAdministration Snapshots { get; }
        public SecretReferenceAdministration Secrets { get; }
        public Fixture(bool companyScope)
        {
            var accessor = new ExecutionScopeAccessor();
            accessor.Set(companyScope ? ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "cfg-gov")
                : ExecutionScope.ForTenant(new(Id(1)), new(Id(3)), "cfg-gov"));
            var clock = new Clock();
            var ids = new UuidV7Generator(clock);
            var tx = new Transactions();
            var perm = new PermStub();
            var store = new Store();
            var audit = new AuditStub();
            var idem = new IdempotencyCompletion(new IdempotencyContext(), new NoIdem());
            Snapshots = new(tx, store, new CfgStub(), new ConfigCatalog(), perm, accessor, clock, ids, audit, idem);
            Secrets = new(tx, store, perm, StepUp, accessor, clock, ids, audit, idem);
        }
    }

    private sealed class Clock : IClock { public DateTimeOffset UtcNow => new(2026, 12, 8, 8, 0, 0, TimeSpan.Zero); }
    private sealed class Transactions : ITransactionRunner { public Guid CurrentTransactionId => Guid.Empty; public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => w(ct); public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => w(ct); }
    private sealed class PermStub : IPermissionService { public Task<bool> HasAsync(PermissionKey p, CancellationToken ct) => Task.FromResult(true); public Task RequireAsync(PermissionKey p, CancellationToken ct) => Task.CompletedTask; public Task<IReadOnlyCollection<string>> GetEffectiveAsync(CancellationToken ct) => Task.FromResult<IReadOnlyCollection<string>>([]); }
    private sealed class AuditStub : IAuditWriter { public Task WriteAsync(AuditEntry e, CancellationToken ct) => Task.CompletedTask; }
    private sealed class NoIdem : IIdempotencyService { public Task<ClaimOutcome> ClaimAsync(IdempotencyRequest r, CancellationToken ct) => throw new NotSupportedException(); public Task LockOwnedAsync(IdempotencyRequest r, Guid t, CancellationToken ct) => throw new NotSupportedException(); public Task CompleteAsync(IdempotencyRequest r, Guid t, IdempotencyResult res, CancellationToken ct) => throw new NotSupportedException(); public Task FailAsync(IdempotencyRequest r, Guid t, ErpError e, CancellationToken ct) => throw new NotSupportedException(); public Task ReleaseAsync(IdempotencyRequest r, Guid t, CancellationToken ct) => throw new NotSupportedException(); }
    private sealed class StepUpStub : IStepUpVerifier { public bool Fail { get; set; } public Task<AuthPolicy> GetEffectivePolicyAsync(CancellationToken ct) => Task.FromResult(AuthPolicy.Default); public Task RequireMfaAsync(Guid id, CancellationToken ct) => Task.CompletedTask; public Task RequireStepUpAsync(Guid id, string act, CancellationToken ct) => Fail ? Task.FromException(new ErpException(new ErpError("iam.step_up.required", ErrorKind.Forbidden, "Step-up"))) : Task.CompletedTask; }
    private sealed class CfgStub : IConfigChangeStore
    {
        public Task<ConfigHead> LockHeadAsync(string k, ConfigTarget t, CancellationToken ct) => throw new NotSupportedException();
        public Task<long> GetLatestRevisionAsync(string k, ConfigTarget t, CancellationToken ct) => Task.FromResult(0L);
        public Task<ConfigChange?> GetAsync(string k, Guid id, ConfigTarget t, bool f, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ConfigChange>> ListAsync(string k, ConfigTarget t, long? b, int l, CancellationToken ct) => throw new NotSupportedException();
        public Task<ConfigResolved> ResolveAsync(ConfigDefinition def, CancellationToken ct) => Task.FromResult(new ConfigResolved(def.Key, def.DefaultValue, "default", 0, null));
        public Task InsertAsync(ConfigChange c, ConfigHead h, CancellationToken ct) => throw new NotSupportedException();
        public Task SetStatusAsync(ConfigChange c, string s, Guid? a, CancellationToken ct) => throw new NotSupportedException();
        public Task ActivateAsync(ConfigChange c, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Store : IConfigGovernanceStore
    {
        private readonly Dictionary<Guid, PolicySnapshot> _snaps = [];
        private readonly Dictionary<Guid, SecretReference> _secrets = [];
        public Task<IReadOnlyList<PolicySnapshot>> ListSnapshotsAsync(string? t, Guid? d, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PolicySnapshot>>(_snaps.Values.ToList());
        public Task<PolicySnapshot?> GetSnapshotAsync(Guid id, CancellationToken ct) => Task.FromResult(_snaps.GetValueOrDefault(id));
        public Task InsertSnapshotAsync(PolicySnapshot s, CancellationToken ct) { _snaps[s.Id] = s; return Task.CompletedTask; }
        public Task InsertInflightMigrationAsync(InflightMigration m, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<SecretReference>> ListSecretsAsync(string? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SecretReference>>(_secrets.Values.ToList());
        public Task<SecretReference?> GetSecretAsync(Guid id, CancellationToken ct) => Task.FromResult(_secrets.GetValueOrDefault(id));
        public Task InsertSecretAsync(SecretReference s, CancellationToken ct) { _secrets[s.Id] = s; return Task.CompletedTask; }
        public Task RotateSecretAsync(SecretReference c, string uri, DateTimeOffset? e, string r, CancellationToken ct) { _secrets[c.Id] = c with { VaultUri = uri, KeyVersion = c.KeyVersion + 1, Version = c.Version + 1 }; return Task.CompletedTask; }
        public Task RevokeSecretAsync(SecretReference c, string r, CancellationToken ct) { _secrets[c.Id] = c with { State = "revoked", Version = c.Version + 1 }; return Task.CompletedTask; }
        public Task InsertSecretAccessAsync(Guid e, Guid s, Guid a, string t, string r, int l, DateTimeOffset ex, CancellationToken ct) => Task.CompletedTask;
    }
}
