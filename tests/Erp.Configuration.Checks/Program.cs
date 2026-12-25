using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Configuration;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Jobs;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;
using Erp.Core.Modules.Assets.Contracts;
using Erp.Core.Modules.Cutover.Contracts;
using Erp.Core.Modules.Document.Contracts;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Core.Modules.Payables.Contracts;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Core.Modules.Receivables.Contracts;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Core.Modules.Treasury.Contracts;
using Erp.Core.Modules.Workflow.Contracts;

namespace Erp.Configuration.Checks;

/// <summary>Unit/policy regression suite. Không chứng minh RLS, SQL trigger, concurrency hoặc rollback DB.</summary>
[Capability("CFG-01")]
[Capability("CFG-03")]
[Capability("CFG-07")]
[Capability("CFG-08")]
internal static class Program
{
    private static async Task Main()
    {
        var catalog = new ConfigCatalog();
        var composed = new ConfigCatalog([new FinanceConfigurationModule()]);
        composed.Require(FinanceConfigKeys.JournalNumberSeries);
        Assert(composed.Get(FinanceConfigKeys.JournalNumberSeries.Key).DefaultValue.GetString() == "BT", "Finance series key must be registered for posting.");
        var definition = catalog.Get(ConfigCatalog.Thresholds.Key);
        Reject(() => catalog.Get("unregistered.key"), "platform.validation.failed");
        foreach (var json in new[]
        {
            "{\"n0\":\"1\",\"n1\":\"10\",\"n2\":\"20\"}",
            "{\"n0\":\"0\",\"n1\":10,\"n2\":\"20\"}",
            "{\"n0\":\"0\",\"n1\":\"-1\",\"n2\":\"20\"}",
            "{\"n0\":\"0\",\"n1\":\"20\",\"n2\":\"10\"}",
            "{\"n0\":\"0\",\"n1\":\"10\",\"n2\":\"20\",\"extra\":true}",
            "{\"n0\":\"0\",\"n1\":\"10\",\"n1\":\"11\",\"n2\":\"20\"}",
        })
        {
            using var document = JsonDocument.Parse(json);
            Reject(() => definition.Validate(document.RootElement), "platform.validation.failed");
        }

        // REQ-BIZ-09 / EXPERIENCE §6.2: ui.locale allowlist (vi, ja, zh-TW, ko, en) and alias normalization; zh-CN rejected.
        var localeDef = catalog.Get(ConfigCatalog.Locale.Key);
        Assert(localeDef.DefaultValue.GetString() == "vi", "ui.locale default must be vi.");
        foreach (var (raw, expected) in new[]
        {
            ("\"vi\"", "vi"), ("\"vi-VN\"", "vi"),
            ("\"ja\"", "ja"), ("\"ja-JP\"", "ja"),
            ("\"zh-TW\"", "zh-TW"),
            ("\"ko\"", "ko"), ("\"ko-KR\"", "ko"),
            ("\"en\"", "en"), ("\"en-US\"", "en"),
        })
        {
            using var doc = JsonDocument.Parse(raw);
            var normalized = localeDef.Validate(doc.RootElement);
            Assert(normalized.GetString() == expected, $"ui.locale {raw} must normalize to {expected}.");
        }
        foreach (var invalidLocale in new[] { "\"zh-CN\"", "\"zh\"", "\"fr\"", "\"\"" })
        {
            using var doc = JsonDocument.Parse(invalidLocale);
            Reject(() => localeDef.Validate(doc.RootElement), "platform.validation.failed");
        }

        var own = new Fixture();
        own.Store.Row = own.Change("pending_approval", own.Actor);
        await RejectAsync(() => own.Handler.TransitionAsync(own.Command(), "approve", default), "iam.sod.same_actor");
        Assert(own.Store.Writes == 0 && own.Effects.Count == 0, "Self-approval must fail before any write.");

        var independent = new Fixture();
        independent.Store.Row = independent.Change("pending_approval", independent.Maker);
        var approved = await independent.Handler.TransitionAsync(independent.Command(), "approve", default);
        Assert(approved.ApprovedBy == independent.Actor && approved.Status == "approved", "Independent approval must bind the approver.");
        Assert(approved.Version == 2 && independent.Effects.Count == 2, "Approval must change version and emit audit/outbox.");
        ConfigIntegrity.Verify(independent.Tenant, definition, approved);
        using (var jsonb = JsonDocument.Parse("{\"n2\":\"500000000\",\"n1\":\"50000000\",\"n0\":\"0\"}"))
        {
            ConfigIntegrity.Verify(independent.Tenant, definition, approved with { Value = jsonb.RootElement.Clone() });
        }
        Reject(() => ConfigIntegrity.Verify(independent.Tenant, definition, approved with { ScopeRef = Guid.NewGuid() }), "configuration.integrity_invalid");

        var stale = new Fixture();
        stale.Store.Row = stale.Change("approved", stale.Maker, stale.Maker2);
        await RejectAsync(() => stale.Handler.TransitionAsync(stale.Command() with { Version = 99 }, "publish", default), "platform.concurrency.version_mismatch");
        Assert(stale.Store.Writes == 0, "Stale If-Match must not mutate configuration.");

        var outside = new Fixture();
        outside.Store.Row = outside.Change("approved", outside.Maker, outside.Maker2) with { ScopeRef = Guid.NewGuid() };
        await RejectAsync(() => outside.Handler.GetAsync(outside.Store.Row.Key, outside.SourceId, default), "platform.resource.not_found");
        Assert(outside.Store.Writes == 0, "A revision in another company must not be projected.");

        var schedule = new Fixture();
        schedule.Store.Row = schedule.Change("approved", schedule.Maker, schedule.Maker2, schedule.Clock.UtcNow.AddHours(1));
        var scheduled = await schedule.Handler.TransitionAsync(schedule.Command(), "publish", default);
        Assert(scheduled.Status == "scheduled" && schedule.Jobs.Requests.Count == 1 && schedule.Store.Activations == 0, "Future publish must schedule without activation.");
        schedule.Clock.UtcNow = schedule.Clock.UtcNow.AddHours(2);
        schedule.Permissions.Denied = ConfigPermissions.Publish.Value;
        await RejectAsync(() => schedule.Handler.ActivateScheduledAsync(new(scheduled.Key, scheduled.Id, scheduled.Checksum), default), "platform.authorization.forbidden");
        Assert(schedule.Store.Activations == 0, "Revoke before execution must prevent activation.");
        schedule.Permissions.Denied = null;
        await schedule.Handler.ActivateScheduledAsync(new(scheduled.Key, scheduled.Id, scheduled.Checksum), default);
        Assert(schedule.Store.Activations == 1, "Due and authorized job must activate.");
        var effects = schedule.Effects.Count;
        await schedule.Handler.ActivateScheduledAsync(new(scheduled.Key, scheduled.Id, scheduled.Checksum), default);
        Assert(schedule.Store.Activations == 1 && schedule.Effects.Count == effects, "Repeated activation must not duplicate effects.");

        var cancelled = new Fixture();
        cancelled.Store.Row = cancelled.Change("cancelled", cancelled.Maker);
        await cancelled.Handler.ActivateScheduledAsync(new(cancelled.Store.Row.Key, cancelled.Store.Row.Id, cancelled.Store.Row.Checksum), default);
        Assert(cancelled.Store.Activations == 0 && cancelled.Effects.Count == 0, "Cancelled schedule must remain inert.");

        var rollback = new Fixture();
        rollback.Store.Row = rollback.Change("active", rollback.Maker, rollback.Maker2);
        var restored = await rollback.Handler.RollbackAsync(rollback.Store.Row.Key, rollback.Store.Row.Id, 1, null, "Restore prior policy", default);
        Assert(restored.Id != rollback.SourceId && restored.Revision == 2 && restored.Status == "pending_approval", "Sensitive rollback must create a new proposal.");

        var replay = new Fixture();
        replay.Store.Row = replay.Change("approved", replay.Maker, replay.Maker2);
        replay.Context.SetReplay(new("configuration.publish", "request-key", "hash"), new(200, "configuration.revision", replay.SourceId, 1, null, null, null, null));
        replay.Permissions.Denied = ConfigPermissions.Publish.Value;
        await RejectAsync(() => replay.Handler.TransitionAsync(replay.Command(), "publish", default), "platform.authorization.forbidden");
        Assert(replay.Store.Writes == 0, "Replay must reauthorize before projection or mutation.");
        await IamPolicyChecks.RunAsync().ConfigureAwait(false);
        await MasterDataPolicyChecks.RunAsync().ConfigureAwait(false);
        await WorkflowPolicyChecks.RunAsync().ConfigureAwait(false);
        await DocumentPolicyChecks.RunAsync().ConfigureAwait(false);
        await FiscalAndTaxPolicyChecks.RunAsync().ConfigureAwait(false);
        await FinanceDrilldownChecks.RunAsync().ConfigureAwait(false);
        await TaxCodePolicyChecks.RunAsync().ConfigureAwait(false);
        await FinanceExtendedPolicyChecks.RunAsync().ConfigureAwait(false);
        await CutoverPolicyChecks.RunAsync().ConfigureAwait(false);
        await ArPolicyChecks.RunAsync().ConfigureAwait(false);
        await ApPolicyChecks.RunAsync().ConfigureAwait(false);
        await TreasuryPolicyChecks.RunAsync().ConfigureAwait(false);
        await TaxCompliancePolicyChecks.RunAsync().ConfigureAwait(false);
        await AssetsPolicyChecks.RunAsync().ConfigureAwait(false);
        await InventoryPolicyChecks.RunAsync().ConfigureAwait(false);
        await PurchasingPolicyChecks.RunAsync().ConfigureAwait(false);
        await SalesPolicyChecks.RunAsync().ConfigureAwait(false);
        await SalesLinesChecks.RunAsync().ConfigureAwait(false);
        await OperationsPolicyChecks.RunAsync().ConfigureAwait(false);
        await S2PolicyChecks.RunAsync().ConfigureAwait(false);
        await MPolicyChecks.RunAsync().ConfigureAwait(false);
        await EPolicyChecks.RunAsync().ConfigureAwait(false);
        await TPolicyChecks.RunAsync().ConfigureAwait(false);
        await VerpPracticesPolicyChecks.RunAsync().ConfigureAwait(false);
        await VerpModulesPolicyChecks.RunAsync().ConfigureAwait(false);
        Erp.Core.Modules.VerpWave1Hrm.Contracts.VerpWave1HrmPolicyChecks.Run();
        Erp.Core.Modules.VerpWave2Inventory.Contracts.VerpWave2InventoryPolicyChecks.Run();
        Erp.Core.Modules.VerpExtendedSuite.Contracts.VerpExtendedSuitePolicyChecks.Run();
        await GoldenFinancialFixtureChecks.RunAsync().ConfigureAwait(false);
        Console.WriteLine("Configuration/IAM/MDM/WFL/DOC/FIN/TAX/AR/AP/CAS/AST/INV/PUR/SAL/OPS/GRC/INT/UXD/CRM/PAY/BIA/WEB/EXT/WMS/SCM/PLN/MFG/QMS/MNT/BUD/CST/HRM/PRJ/SVC/RET/ICO/CON/EPM/ENT/GLOBAL/VERP-BP/VERP-MODULES/VERP-WAVES1-6/Golden policy checks passed. DB/HTTP/worker/UX verification remains separate.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Reject(Action action, string code)
    {
        try { action(); }
        catch (ErpException exception) when (exception.Error.Code == code) { return; }
        throw new InvalidOperationException("Expected rejection: " + code);
    }

    private static async Task RejectAsync(Func<Task> action, string code)
    {
        try { await action().ConfigureAwait(false); }
        catch (ErpException exception) when (exception.Error.Code == code) { return; }
        throw new InvalidOperationException("Expected rejection: " + code);
    }

    private sealed class Fixture
    {
        public Guid Tenant { get; } = Guid.Parse("00000000-0000-0000-0000-000000000001");
        public Guid Company { get; } = Guid.Parse("00000000-0000-0000-0000-000000000002");
        public Guid Actor { get; } = Guid.Parse("00000000-0000-0000-0000-000000000003");
        public Guid Maker { get; } = Guid.Parse("00000000-0000-0000-0000-000000000004");
        public Guid Maker2 { get; } = Guid.Parse("00000000-0000-0000-0000-000000000005");
        public Guid SourceId { get; } = Guid.Parse("00000000-0000-0000-0000-000000000006");
        public FakeStore Store { get; } = new();
        public FixedClock Clock { get; } = new();
        public Grants Permissions { get; } = new();
        public List<string> Effects { get; } = [];
        public JobSink Jobs { get; } = new();
        public IdempotencyContext Context { get; } = new();
        public ConfigChangeHandler Handler { get; }

        public Fixture()
        {
            var scopes = new ExecutionScopeAccessor();
            scopes.Set(ExecutionScope.ForCompany(new(Tenant), new(Company), new(Actor), "config-check"));
            var sink = new EffectsSink(Effects);
            Handler = new ConfigChangeHandler(new TransactionStub(), Store, new ConfigCatalog(), Permissions, scopes,
                new UuidV7Generator(Clock), Clock, sink, sink, Jobs, new IdempotencyCompletion(Context, new NoIdempotencyIo()));
        }

        public ConfigTransition Command() => new(Store.Row!.Key, Store.Row.Id, Store.Row.Version, Store.Row.Checksum, "Reviewed policy");
        public ConfigChange Change(string status, Guid maker, Guid? approver = null, DateTimeOffset? effective = null)
        {
            var definition = new ConfigCatalog().Get(ConfigCatalog.Thresholds.Key);
            var row = new ConfigChange(SourceId, definition.Key, ConfigScopeType.Company, Company, 1, 1, status, "", definition.DefaultValue,
                1, true, effective ?? Clock.UtcNow, maker, approver, "Initial policy");
            return row with { Checksum = ConfigIntegrity.Compute(Tenant, definition, row) };
        }
    }

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 7, 8, 0, 0, TimeSpan.Zero); }
    private sealed class TransactionStub : ITransactionRunner
    {
        public Guid CurrentTransactionId => Guid.Empty;
        public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) => work(cancellationToken);
        public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) => work(cancellationToken);
    }
    private sealed class Grants : IPermissionService
    {
        public string? Denied { get; set; }
        public Task<bool> HasAsync(PermissionKey permission, CancellationToken cancellationToken) => Task.FromResult(permission.Value != Denied);
        public Task RequireAsync(PermissionKey permission, CancellationToken cancellationToken)
            => permission.Value == Denied ? Task.FromException(new ErpException(PlatformErrors.Forbidden(permission.Value))) : Task.CompletedTask;
        public Task<IReadOnlyCollection<string>> GetEffectiveAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyCollection<string>>([]);
    }
    private sealed class EffectsSink(List<string> effects) : IAuditWriter, IOutboxWriter
    {
        public Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken) { effects.Add(entry.Action); return Task.CompletedTask; }
        public Task<Guid> AppendAsync(IntegrationEvent integrationEvent, CancellationToken cancellationToken) { effects.Add(integrationEvent.EventType); return Task.FromResult(Guid.NewGuid()); }
    }
    private sealed class JobSink : IJobScheduler
    {
        public List<JobRequest> Requests { get; } = [];
        public Task<Guid> ScheduleAsync(JobRequest request, CancellationToken cancellationToken) { Requests.Add(request); return Task.FromResult(Guid.NewGuid()); }
    }
    private sealed class FakeStore : IConfigChangeStore
    {
        public ConfigChange? Row { get; set; }
        public int Writes { get; private set; }
        public int Activations { get; private set; }
        public Task<ConfigHead> LockHeadAsync(string key, ConfigTarget target, CancellationToken cancellationToken) => Task.FromResult(new ConfigHead(Guid.Empty, Row?.Revision ?? 0));
        public Task<long> GetLatestRevisionAsync(string key, ConfigTarget target, CancellationToken cancellationToken) => Task.FromResult(Row?.Revision ?? 0);
        public Task<ConfigChange?> GetAsync(string key, Guid id, ConfigTarget target, bool forUpdate, CancellationToken cancellationToken)
            => Task.FromResult(Row is { } row && row.Id == id && row.Key == key && row.ScopeType == target.ScopeType && row.ScopeRef == target.ScopeRef ? Row : null);
        public Task<IReadOnlyList<ConfigChange>> ListAsync(string key, ConfigTarget target, long? beforeRevision, int limit, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ConfigChange>>(Row is null ? [] : [Row]);
        public Task<ConfigResolved> ResolveAsync(ConfigDefinition definition, CancellationToken cancellationToken) => Task.FromResult(new ConfigResolved(definition.Key, definition.DefaultValue, "default", 0, null));
        public Task InsertAsync(ConfigChange change, ConfigHead head, CancellationToken cancellationToken) { Row = change; Writes++; return Task.CompletedTask; }
        public Task SetStatusAsync(ConfigChange change, string status, Guid? approvedBy, CancellationToken cancellationToken)
        {
            Row = change with { Status = status, Version = change.Version + 1, ApprovedBy = approvedBy ?? change.ApprovedBy };
            Writes++;
            return Task.CompletedTask;
        }
        public Task ActivateAsync(ConfigChange change, CancellationToken cancellationToken) { Activations++; return SetStatusAsync(change, "active", null, cancellationToken); }
    }
    private sealed class NoIdempotencyIo : IIdempotencyService
    {
        public Task<ClaimOutcome> ClaimAsync(IdempotencyRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task LockOwnedAsync(IdempotencyRequest request, Guid ownerToken, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task CompleteAsync(IdempotencyRequest request, Guid ownerToken, IdempotencyResult result, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task FailAsync(IdempotencyRequest request, Guid ownerToken, ErpError error, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task ReleaseAsync(IdempotencyRequest request, Guid ownerToken, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
