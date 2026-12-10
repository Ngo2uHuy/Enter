using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Inventory.Application;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Inventory.Contracts;

internal static partial class InventoryPolicyChecks
{
    private static async Task RunOpsAsync(IExecutionScopeAccessor acc, StubClock clk, UuidV7Generator ids, StubTx tx, StubPerms perm, StubAudit aud, IdempotencyCompletion idem, InventoryStoreStub st)
    {
        var cost = new InventoryCostingService(tx, st, perm, acc, ids, aud, idem);
        var trf = new InventoryTransferService(tx, st, perm, acc, ids, aud, idem);
        var tdoc = new InventoryTransferDocService(tx, st, new SeqNumStub(), perm, acc, ids, aud, idem);
        var adj = new InventoryAdjustmentService(tx, st, perm, acc, ids, aud, idem);
        var cnt = new InventoryCountService(tx, st, perm, acc, clk, ids, aud, idem);

        var t = await trf.CreateAsync("TRF-01", Id(10), Id(11), Id(20), "4", new(2026, 12, 2), default);
        var shipped = await trf.ShipAsync(t.Id, t.Version, default);
        Assert(shipped.Status == "in_transit" && (await st.GetBalanceAsync(Id(11), Id(20), default)) is null, "Q7 dest untouched before receive.");
        await RejectAsync(() => trf.ReceiveAsync(t.Id, shipped.Version, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "inv-check"));
        Assert((await trf.ReceiveAsync(t.Id, shipped.Version, default)).Status == "received", "Independent receive.");
        var d1 = await tdoc.IssueAsync(t.Id, "K26NAA", "REQ-TRF-1", "Truck 29C", default);
        Assert((await tdoc.IssueAsync(t.Id, "K26NAA", "REQ-TRF-1", "Truck 29C", default)).DocumentNo == d1.DocumentNo, "INV-13 idempotent.");

        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "inv-check"));
        var a = await adj.CreateAsync(Id(10), Id(20), new(2026, 12, 3), "-1", "1000", "DMG", "Damaged", default);
        await RejectAsync(() => adj.ApproveAsync(a.Id, a.Version, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "inv-check"));
        var aApp = await adj.ApproveAsync(a.Id, a.Version, default);
        await RejectAsync(() => adj.PostAsync(a.Id, aApp.Version, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "inv-check"));
        Assert((await adj.PostAsync(a.Id, aApp.Version, default)).Status == "posted", "Adjustment posted.");

        var c0 = await cnt.CreateAndFreezeAsync(Id(10), Id(20), new(2026, 12, 4), default);
        var cRec = await cnt.RecordAsync(c0.Id, c0.Version, "4", default);
        await RejectAsync(() => cnt.ApproveVarianceAsync(c0.Id, cRec.Version, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "inv-check"));
        var cApp = await cnt.ApproveVarianceAsync(c0.Id, cRec.Version, default);
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "inv-check"));
        Assert((await cnt.PostVarianceAsync(c0.Id, cApp.Version, default)).Status == "posted", "Count posted.");

        var pol = await cost.CreatePolicyAsync("MA-STD", "TRADE", "moving_average", false, new(2026, 1, 1), default);
        await RejectAsync(() => cost.ApprovePolicyAsync(pol.Id, pol.Version, default), "iam.sod.same_actor");
        var cr1 = await cost.RunCostingAsync("2026-12", "moving_average", "recost_forward", "5200000", "5066667", default);
        Assert((await cost.RunCostingAsync("2026-12", "moving_average", "recost_forward", "5200000", "5066667", default)).Id == cr1.Id, "Cost run idempotent.");
    }
}
