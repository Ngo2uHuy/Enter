using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Inventory.Application;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Numbering;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Inventory.Contracts;

/// <summary>Deferred INV-01..06/13 (ALG-03/04, F4, Q2, Q7) policy checks; chỉ compile trong coding (SEQ-01).</summary>
[Capability("INV-01")]
[Capability("INV-02")]
[Capability("INV-03")]
[Capability("INV-04")]
[Capability("INV-05")]
[Capability("INV-06")]
[Capability("INV-13")]
internal static partial class InventoryPolicyChecks
{
    public static async Task RunAsync()
    {
        var (issueCost, remVal) = InventoryCostingMath.ComputeWeightedAverageIssue(300m, 15_200_000m, 100m, 0);
        Assert(issueCost == 5_066_667m && remVal == 10_133_333m, "F4 weighted average exact remainder.");
        var (cons, fifoTot) = InventoryCostingMath.ConsumeFifoLayers([new(Id(1), 10m, 100m, 1000m), new(Id(2), 10m, 120m, 1200m)], 15m, 0);
        Assert(cons.Count == 2 && fifoTot == 1600m, "ALG-03 FIFO layers exact.");
        Assert(InventoryCostingMath.ComputeRecostDelta(5_200_000m, 5_066_667m, 0) == 133_333m, "PM-047 recost delta.");

        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "inv-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new InventoryStoreStub();
        var stock = new InventoryStockService(tx, st, perm, acc, ids, aud, idem);

        var m1 = await stock.PostMovementAsync(new(2026, 12, 1), Id(10), Id(20), "receipt", "in", "10", "1000", "VND", "PUR.GR", Id(30), 1, null, "moving_average", default);
        Assert((await stock.PostMovementAsync(new(2026, 12, 1), Id(10), Id(20), "receipt", "in", "10", "1000", "VND", "PUR.GR", Id(30), 1, null, "moving_average", default)).Id == m1.Id, "Movement replay idempotent.");
        await RejectAsync(() => stock.PostMovementAsync(new(2026, 12, 2), Id(10), Id(20), "issue", "out", "15", "0", "VND", "SAL.DO", Id(31), 1, null, "moving_average", default), "inv.stock.insufficient");
        perm.Denied.Add(InventoryPermissions.StockViewValue.Value);
        var masked = await stock.ListBalancesAsync(Id(10), 10, default);
        Assert(masked.Count == 1 && masked[0].TotalValue is null && masked[0].MovingAvgCost is null, "INV-01 value masked.");
        perm.Denied.Clear();

        await RunOpsAsync(acc, clk, ids, tx, perm, aud, idem, st).ConfigureAwait(false);
    }

    private sealed class SeqNumStub : INumberingService
    {
        private long _n;
        public Task<DocumentNumber> NextAsync(NumberingRequest r, CancellationToken ct) => Task.FromResult(new DocumentNumber(r.DocType, r.Series, r.PeriodKey, ++_n, $"{r.Series}-{_n:D6}"));
    }
}
