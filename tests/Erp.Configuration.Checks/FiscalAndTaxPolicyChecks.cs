using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Platform.Idempotency;
using Erp.Configuration.Checks;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Finance.Contracts;

/// <summary>Deferred FIN-01/02 policy checks; chỉ compile trong coding, chạy tại WP-10.</summary>
[Capability("FIN-01")]
[Capability("FIN-02")]
internal static class FiscalAndTaxPolicyChecks
{
    public static async Task RunAsync()
    {
        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "fin-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var cur = new StubCurrency(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var finStore = new FinStoreStub();
        var ledgers = new LedgerAdministration(tx, finStore, cur, perm, acc, ids, aud, idem);
        var periods = new FiscalPeriodAdministration(tx, finStore, perm, new StubStepUp(), acc, clk, ids, aud, idem);

        var led = await ledgers.CreateLedgerAsync(new("MAIN", "Primary VND", "primary", "TT99", "VND"), default);
        var p1 = await periods.CreatePeriodAsync(new(led.Id, 2026, 1, new(2026, 1, 1), new(2026, 1, 31)), default);
        await RejectAsync(() => periods.CreatePeriodAsync(new(led.Id, 2026, 2, new(2026, 1, 15), new(2026, 2, 28)), default), "fin.period.overlap");
        await RejectAsync(() => periods.HardCloseAsync(p1.Id, 1, default), "fin.period.subledgers_open");
        foreach (var sub in FiscalPeriodAdministration.RequiredSubledgers) await periods.CloseSubledgerAsync(p1.Id, sub, default);
        var closed = await periods.HardCloseAsync(p1.Id, 1, default);
        Assert(closed.State == "closed", "Hard close succeeds once subledgers closed.");
        var reopenReq = await periods.RequestReopenAsync(new(p1.Id, "Audit adj"), default);
        await RejectAsync(() => periods.ApproveReopenAsync(reopenReq.Id, 1, Id(10), default), "iam.sod.same_actor");
    }

    private sealed class FinStoreStub : IFinanceFoundationStore
    {
        private readonly Dictionary<Guid, LedgerDto> _l = [];
        private readonly Dictionary<Guid, FiscalPeriodDto> _p = [];
        private readonly Dictionary<Guid, PeriodReopenRequestDto> _r = [];
        public Task<IReadOnlyList<LedgerDto>> ListLedgersAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<LedgerDto>>(_l.Values.ToList());
        public Task<LedgerDto?> GetLedgerByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(_l.GetValueOrDefault(id));
        public Task InsertLedgerAsync(LedgerDto l, CancellationToken ct) { _l[l.Id] = l; return Task.CompletedTask; }
        public Task<IReadOnlyList<FinanceDimensionTypeDto>> ListDimensionTypesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<FinanceDimensionTypeDto>>([]);
        public Task InsertDimensionTypeAsync(FinanceDimensionTypeDto t, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<FinanceDimensionValueDto>> ListDimensionValuesAsync(Guid? tid, CancellationToken ct) => Task.FromResult<IReadOnlyList<FinanceDimensionValueDto>>([]);
        public Task InsertDimensionValueAsync(FinanceDimensionValueDto v, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<FiscalPeriodDto>> ListPeriodsAsync(Guid? lid, int? fy, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<FiscalPeriodDto>>(_p.Values.ToList());
        public Task<FiscalPeriodDto?> GetPeriodAsync(Guid id, CancellationToken ct) => Task.FromResult(_p.GetValueOrDefault(id));
        public Task<bool> HasOverlappingPeriodAsync(Guid lid, DateOnly s, DateOnly e, CancellationToken ct) => Task.FromResult(_p.Values.Any(x => x.LedgerId == lid && x.StartDate <= e && x.EndDate >= s));
        public Task InsertPeriodAsync(FiscalPeriodDto p, CancellationToken ct) { _p[p.Id] = p; return Task.CompletedTask; }
        public Task CloseSubledgerAsync(Guid pid, string sub, Guid by, DateTimeOffset at, CancellationToken ct) { var cur = _p[pid]; _p[pid] = cur with { Subledgers = cur.Subledgers.Select(s => s.Subledger == sub ? s with { State = "closed", ClosedBy = by, ClosedAt = at } : s).ToList() }; return Task.CompletedTask; }
        public Task UpdatePeriodStateAsync(FiscalPeriodDto p, string st, Guid? by, DateTimeOffset? at, CancellationToken ct) { _p[p.Id] = p with { State = st, ClosedBy = by, ClosedAt = at, Version = p.Version + 1 }; return Task.CompletedTask; }
        public Task<IReadOnlyList<PeriodReopenRequestDto>> ListReopenRequestsAsync(Guid? pid, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PeriodReopenRequestDto>>(_r.Values.ToList());
        public Task<PeriodReopenRequestDto?> GetReopenRequestAsync(Guid id, CancellationToken ct) => Task.FromResult(_r.GetValueOrDefault(id));
        public Task InsertReopenRequestAsync(PeriodReopenRequestDto r, CancellationToken ct) { _r[r.Id] = r; return Task.CompletedTask; }
        public Task ApproveReopenRequestAsync(PeriodReopenRequestDto r, FiscalPeriodDto p, Guid by, DateTimeOffset at, CancellationToken ct) { _r[r.Id] = r with { Status = "approved", ApprovedBy = by, ApprovedAt = at, StepUpVerified = true, Version = r.Version + 1 }; _p[p.Id] = p with { State = "open", Version = p.Version + 1 }; return Task.CompletedTask; }
    }
}

