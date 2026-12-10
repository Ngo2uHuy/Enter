using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Time;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Reference;
using Erp.Core.Platform.Transactions;

namespace Erp.Configuration.Checks;

internal static class PolicyCheckHelpers
{
    public static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    public static async Task RejectAsync(Func<Task> action, string code)
    {
        try { await action().ConfigureAwait(false); }
        catch (ErpException ex) when (ex.Error.Code == code || ex.Error.Fields?.Any(f => f.Code == code) == true) { return; }
        throw new InvalidOperationException("Expected rejection: " + code);
    }
    public static Guid Id(int n) => Guid.Parse("00000000-0000-0000-0000-" + n.ToString("D12", System.Globalization.CultureInfo.InvariantCulture));
}

internal sealed class MutableScopeAccessor : Erp.BuildingBlocks.Scope.IExecutionScopeAccessor
{
    private Erp.BuildingBlocks.Scope.ExecutionScope? _scope;
    public bool HasScope => _scope is not null;
    public Erp.BuildingBlocks.Scope.ExecutionScope Current => _scope ?? throw new ErpException(PlatformErrors.ScopeMissing("execution"));
    public void Set(Erp.BuildingBlocks.Scope.ExecutionScope scope) => _scope = scope;
}

internal sealed class StubClock : IClock { public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero); }
internal sealed class StubTx : ITransactionRunner { public Guid CurrentTransactionId => Guid.Empty; public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => w(ct); public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => w(ct); }
internal sealed class StubPerms : IPermissionService
{
    public HashSet<string> Denied { get; } = new(StringComparer.Ordinal);
    public Task<bool> HasAsync(PermissionKey p, CancellationToken ct) => Task.FromResult(!Denied.Contains(p.Value));
    public Task RequireAsync(PermissionKey p, CancellationToken ct) => Denied.Contains(p.Value) ? Task.FromException(new ErpException(PlatformErrors.Forbidden(p.Value))) : Task.CompletedTask;
    public Task<IReadOnlyCollection<string>> GetEffectiveAsync(CancellationToken ct) => Task.FromResult<IReadOnlyCollection<string>>([]);
}
internal sealed class StubAudit : IAuditWriter { public Task WriteAsync(AuditEntry e, CancellationToken ct) => Task.CompletedTask; }
internal sealed class StubCurrency : ICurrencyCatalog { public Task<Currency?> FindAsync(string c, CancellationToken ct) => Task.FromResult<Currency?>(c == "VND" ? new Currency("VND", 0) : c == "USD" ? new Currency("USD", 2) : null); }
internal sealed class StubStepUp : IStepUpVerifier { public Task<AuthPolicy> GetEffectivePolicyAsync(CancellationToken ct) => Task.FromResult(AuthPolicy.Default); public Task RequireMfaAsync(Guid s, CancellationToken ct) => Task.CompletedTask; public Task RequireStepUpAsync(Guid s, string a, CancellationToken ct) => Task.CompletedTask; }
internal sealed class StubNoIdem : IIdempotencyService { public Task<ClaimOutcome> ClaimAsync(IdempotencyRequest r, CancellationToken ct) => throw new NotSupportedException(); public Task LockOwnedAsync(IdempotencyRequest r, Guid t, CancellationToken ct) => throw new NotSupportedException(); public Task CompleteAsync(IdempotencyRequest r, Guid t, IdempotencyResult res, CancellationToken ct) => throw new NotSupportedException(); public Task FailAsync(IdempotencyRequest r, Guid t, ErpError e, CancellationToken ct) => throw new NotSupportedException(); public Task ReleaseAsync(IdempotencyRequest r, Guid t, CancellationToken ct) => throw new NotSupportedException(); }
