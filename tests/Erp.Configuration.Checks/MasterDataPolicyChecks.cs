using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.MasterData.Application;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Reference;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.MasterData.Contracts;

/// <summary>Deferred MDM-01..06 &amp; MDM-08 policy checks, chỉ compile trong coding và chạy tại WP-10.</summary>
[Capability("MDM-01")]
[Capability("MDM-02")]
[Capability("MDM-03")]
[Capability("MDM-04")]
[Capability("MDM-05")]
[Capability("MDM-06")]
[Capability("MDM-08")]
internal static class MasterDataPolicyChecks
{
    public static async Task RunAsync()
    {
        Assert(MasterDataMath.ConvertQuantity(2.5m, 12m, 0) == 30m, "Box-to-piece conversion must be exact decimal.");
        Assert(MasterDataMath.ComputeDueDate(new DateOnly(2026, 12, 1), 11, "next_business_day") == new DateOnly(2026, 12, 14), "Saturday due date must roll to Monday.");
        Assert(MasterDataMath.ComputeDueDate(new DateOnly(2026, 12, 1), 11, "previous_business_day") == new DateOnly(2026, 12, 11), "Saturday due date must roll back to Friday.");

        var fx = new Fixture();
        var party = await fx.Parties.SaveAsync(new(null, null, "P001", "Dual Partner Co", "organization", true, true, "0101234567", null, null, null, "active"), default);
        Assert(party.IsCustomer && party.IsSupplier, "Single party must serve both customer and supplier roles.");
        var bank = await fx.Parties.ProposeBankAccountAsync(new(party.Id, "VCB", "VCB", "0011001234567", "Dual Partner Co", "VND"), default);
        Assert(bank.AccountNumber.StartsWith("••••", StringComparison.Ordinal) && bank.Status == "pending_approval", "Party bank detail must be masked and await approval.");
        await Reject(() => fx.Parties.ApproveBankAccountAsync(bank.Id, 1, default), "mdm.party_bank.independent_required");
        await Reject(() => fx.Parties.MergeAsync(new(party.Id, 1, party.Id, "Self merge"), default), "platform.validation.failed");

        var co = new Fixture(companyScope: true);
        var rate = await co.FxRates.CreateRateAsync(new("spot", "USD", "VND", "direct", "25450", new DateOnly(2026, 12, 8), "VCB"), default);
        await Reject(() => co.FxRates.ApproveRateAsync(rate.Id, 1, default), "mdm.fx_rate.independent_required");

        co.CoaStore.Account = co.CoaStore.Account with { UsedInJournals = true };
        await Reject(() => co.Coa.SaveAccountAsync(new(co.CoaStore.Account.Id, 1, "111", "Cash", "asset", "debit", true, "inactive", new DateOnly(2026, 1, 1), null, null), default), "mdm.coa.account_in_use");
        await Reject(() => co.Coa.SaveRoleBindingAsync(new("TT58", 2026, "cash", co.CoaStore.Account.Id, [], "active"), default), "LEGAL_BINDING_NOT_APPROVED");
    }

    private static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static async Task Reject(Func<Task> action, string code)
    {
        try { await action().ConfigureAwait(false); }
        catch (ErpException exception) when (exception.Error.Code == code) { return; }
        throw new InvalidOperationException("Expected MDM rejection: " + code);
    }
    private static Guid Id(int value) => Guid.Parse("00000000-0000-0000-0000-" + value.ToString("D12", System.Globalization.CultureInfo.InvariantCulture));

    private sealed class Fixture
    {
        public CoaStub CoaStore { get; } = new();
        public PartyAdministration Parties { get; }
        public FxRateAdministration FxRates { get; }
        public CoaAdministration Coa { get; }
        public Fixture(bool companyScope = false)
        {
            var accessor = new ExecutionScopeAccessor();
            accessor.Set(companyScope ? ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "mdm-check")
                : ExecutionScope.ForTenant(new(Id(1)), new(Id(3)), "mdm-check"));
            var clock = new Clock();
            var ids = new UuidV7Generator(clock);
            var tx = new Transactions();
            var perm = new PermStub();
            var audit = new AuditStub();
            var idem = new IdempotencyCompletion(new IdempotencyContext(), new NoIdem());
            var cur = new CurStub();
            Parties = new(tx, new PartyStub(), cur, perm, new MaskStub(), accessor, clock, ids, audit, idem);
            FxRates = new(tx, CoaStore, cur, perm, accessor, ids, audit, idem);
            Coa = new(tx, CoaStore, perm, accessor, ids, audit, idem);
        }
    }

    private sealed class Clock : IClock { public DateTimeOffset UtcNow => new(2026, 12, 8, 8, 0, 0, TimeSpan.Zero); }
    private sealed class Transactions : ITransactionRunner { public Guid CurrentTransactionId => Guid.Empty; public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => w(ct); public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => w(ct); }
    private sealed class PermStub : IPermissionService { public Task<bool> HasAsync(PermissionKey p, CancellationToken ct) => Task.FromResult(true); public Task RequireAsync(PermissionKey p, CancellationToken ct) => Task.CompletedTask; public Task<IReadOnlyCollection<string>> GetEffectiveAsync(CancellationToken ct) => Task.FromResult<IReadOnlyCollection<string>>([]); }
    private sealed class AuditStub : IAuditWriter { public Task WriteAsync(AuditEntry e, CancellationToken ct) => Task.CompletedTask; }
    private sealed class CurStub : ICurrencyCatalog { public Task<Currency?> FindAsync(string c, CancellationToken ct) => Task.FromResult<Currency?>(c == "USD" ? new Currency("USD", 2) : c == "VND" ? new Currency("VND", 0) : null); }
    private sealed class MaskStub : IFieldMaskingService { public string? Mask(string? v, string s) => string.IsNullOrEmpty(v) ? v : "••••" + (v.Length > 4 ? v[^4..] : ""); public Task<string?> ApplyAsync(string k, string? v, CancellationToken ct) => Task.FromResult(v); }
    private sealed class NoIdem : IIdempotencyService { public Task<ClaimOutcome> ClaimAsync(IdempotencyRequest r, CancellationToken ct) => throw new NotSupportedException(); public Task LockOwnedAsync(IdempotencyRequest r, Guid t, CancellationToken ct) => throw new NotSupportedException(); public Task CompleteAsync(IdempotencyRequest r, Guid t, IdempotencyResult res, CancellationToken ct) => throw new NotSupportedException(); public Task FailAsync(IdempotencyRequest r, Guid t, ErpError e, CancellationToken ct) => throw new NotSupportedException(); public Task ReleaseAsync(IdempotencyRequest r, Guid t, CancellationToken ct) => throw new NotSupportedException(); }
    private sealed class PartyStub : IPartyStore
    {
        private readonly Dictionary<Guid, PartyDto> _parties = [];
        private readonly Dictionary<Guid, PartyBankAccountDto> _banks = [];
        public Task<IReadOnlyList<PartyDto>> ListPartiesAsync(string? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PartyDto>>(_parties.Values.ToList());
        public Task<PartyDto?> GetPartyAsync(Guid id, CancellationToken ct) => Task.FromResult(_parties.GetValueOrDefault(id));
        public Task InsertPartyAsync(PartyDto p, CancellationToken ct) { _parties[p.Id] = p; return Task.CompletedTask; }
        public Task UpdatePartyAsync(PartyDto p, CancellationToken ct) { _parties[p.Id] = p with { Version = p.Version + 1 }; return Task.CompletedTask; }
        public Task<IReadOnlyList<PartyBankAccountDto>> ListBankAccountsAsync(Guid pid, CancellationToken ct) => Task.FromResult<IReadOnlyList<PartyBankAccountDto>>(_banks.Values.ToList());
        public Task<PartyBankAccountDto?> GetBankAccountAsync(Guid id, CancellationToken ct) => Task.FromResult(_banks.GetValueOrDefault(id));
        public Task InsertBankAccountAsync(PartyBankAccountDto b, CancellationToken ct) { _banks[b.Id] = b; return Task.CompletedTask; }
        public Task ApproveBankAccountAsync(PartyBankAccountDto b, Guid app, CancellationToken ct) { _banks[b.Id] = b with { Status = "active", ApprovedBy = app, Version = b.Version + 1 }; return Task.CompletedTask; }
        public Task MergePartyAsync(PartyDto s, PartyDto t, PartyMergeDto log, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class CoaStub : IRatesTermsCoaStore
    {
        private readonly Dictionary<Guid, ExchangeRateDto> _rates = [];
        public CoaAccountDto Account { get; set; } = new(Id(70), "111", "Cash", "asset", "debit", true, "active", new DateOnly(2026, 1, 1), null, null, false, 1);
        public Task<IReadOnlyList<ExchangeRateDto>> ListRatesAsync(string? rt, DateOnly? dt, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ExchangeRateDto>>(_rates.Values.ToList());
        public Task<ExchangeRateDto?> GetRateAsync(Guid id, CancellationToken ct) => Task.FromResult(_rates.GetValueOrDefault(id));
        public Task InsertRateAsync(ExchangeRateDto r, decimal n, CancellationToken ct) { _rates[r.Id] = r; return Task.CompletedTask; }
        public Task ApproveRateAsync(ExchangeRateDto r, Guid app, CancellationToken ct) { _rates[r.Id] = r with { Status = "approved", ApprovedBy = app, Version = r.Version + 1 }; return Task.CompletedTask; }
        public Task<IReadOnlyList<PaymentTermDto>> ListPaymentTermsAsync(string? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PaymentTermDto>>([]);
        public Task InsertPaymentTermAsync(PaymentTermDto t, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<CoaAccountDto>> ListAccountsAsync(string? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CoaAccountDto>>([Account]);
        public Task<CoaAccountDto?> GetAccountAsync(Guid id, CancellationToken ct) => Task.FromResult<CoaAccountDto?>(Account.Id == id ? Account : null);
        public Task InsertAccountAsync(CoaAccountDto a, CancellationToken ct) { Account = a; return Task.CompletedTask; }
        public Task UpdateAccountAsync(CoaAccountDto a, CancellationToken ct) { Account = a with { Version = a.Version + 1 }; return Task.CompletedTask; }
        public Task<IReadOnlyList<AccountRoleBindingDto>> ListRoleBindingsAsync(string? r, int? fy, CancellationToken ct) => Task.FromResult<IReadOnlyList<AccountRoleBindingDto>>([]);
        public Task UpsertRoleBindingAsync(AccountRoleBindingDto b, CancellationToken ct) => Task.CompletedTask;
    }
}
