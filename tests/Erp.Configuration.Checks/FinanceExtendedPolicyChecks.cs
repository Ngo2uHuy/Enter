using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Finance.Application;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Finance.Contracts;

/// <summary>Deferred FIN-04/05/08/09/17/18/19/20/21 policy checks (VN-F04/VN-F06/F2/F8); chỉ compile trong coding.</summary>
[Capability("FIN-04")]
[Capability("FIN-05")]
[Capability("FIN-08")]
[Capability("FIN-09")]
[Capability("FIN-17")]
[Capability("FIN-18")]
[Capability("FIN-19")]
[Capability("FIN-20")]
[Capability("FIN-21")]
internal static class FinanceExtendedPolicyChecks
{
    public static async Task RunAsync()
    {
        // Q8 / PM-124 rounding bound: VN-F04 delta=1 within bound for 3 components, delta=50 exceeds bound.
        FinanceExtendedMath.ValidateRoundingBound(1m, 3, 0);
        try { FinanceExtendedMath.ValidateRoundingBound(50m, 3, 0); throw new InvalidOperationException("Expected rounding error."); }
        catch (ErpException ex) when (ex.Error.Code == "fin.rounding.bound_exceeded") { }

        // F2 / PM-112..113 FX revaluation: 400 USD AR (carrying 10M, close 24900 -> -40k) + 600 USD bank (carrying 15.18M -> -240k) => -280k.
        var (_, netFx) = FinanceExtendedMath.ComputeFxRevaluation(
            [new("131", true, 400m, 10_000_000m), new("112", true, 600m, 15_180_000m)], 24_900m, 25_000m, 0);
        Assert(netFx == -280_000m, "F2 FX revaluation net loss must be -280,000 VND.");

        // F8 / PM-115..118 closing 911 -> 4212: ending 911 = 0, profit = 7.6M.
        var close = FinanceExtendedMath.ComputeClosing911(45_000_000m, 500_000m, 180_000m, 300_000m, 25_250_000m, 40_000m, 2_000_000m, 8_000_000m, 190_000m, 1_900_000m);
        Assert(close.NetProfitLoss == 7_600_000m && close.Ending911Balance == 0m, "F8 closing must yield 7.6M profit and 0 balance on 911.");

        // FIN-20 / PM-122 VND translation (no GL journal).
        var tr = FinanceExtendedMath.TranslateFinancialsToVnd(1000m, 400m, 500m, 100m, 25_000m, 24_800m, 24_000m);
        Assert(tr.AssetsVnd == 25_000_000m && tr.TranslationEquityDiff == 520_000m, "VND translation equity diff must balance.");

        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "fin-ext-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new FinExtStoreStub();
        var post = new StubPosting();
        var rep = new FinanceReportingAndCloseService(tx, st, post, perm, new StubStepUp(), acc, ids, aud, idem);
        var prov = new FinanceProvisionService(tx, st, post, perm, acc, ids, aud, idem);

        // VN-F06: TT58 statutory report fails closed.
        await RejectAsync(() => rep.GenerateStatutoryReportAsync(Id(50), "TT58", "balance_sheet", 2026, new(2026, 1, 1), new(2026, 12, 31), "v1", "{}", default), "LEGAL_BINDING_NOT_APPROVED");
        var tt99 = await rep.GenerateStatutoryReportAsync(Id(50), "TT99", "balance_sheet", 2026, new(2026, 1, 1), new(2026, 12, 31), "v1", "{}", default);
        await RejectAsync(() => rep.ApproveStatutoryReportAsync(tt99.Id, 1, default), "iam.sod.same_actor");

        var p = await prov.CalculateAsync(Id(50), Id(51), "ar_bad_debt", "Overdue > 365d", "1000000", "VND", "tt48-v1", default);
        await RejectAsync(() => prov.ApproveAsync(p.Id, 1, default), "iam.sod.same_actor");
    }

    private sealed class StubPosting : IPostingService
    {
        public Task<PeriodLock> LockPeriodAsync(Guid l, DateOnly d, CancellationToken ct) => Task.FromResult(new PeriodLock(l, Id(51), d, d, "open"));
        public Task<PostingResult> PostAsync(PostingRequest r, CancellationToken ct) => Task.FromResult(new PostingResult(Id(99), "BT-001", false));
    }
}
