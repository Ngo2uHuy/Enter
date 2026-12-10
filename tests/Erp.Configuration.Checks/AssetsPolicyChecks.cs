using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Assets.Application;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Assets.Contracts;

/// <summary>Deferred AST-01..04/06/09 (ALG-30, F6) policy checks; chỉ compile trong coding (SEQ-01).</summary>
[Capability("AST-01")]
[Capability("AST-02")]
[Capability("AST-03")]
[Capability("AST-04")]
[Capability("AST-06")]
[Capability("AST-09")]
internal static class AssetsPolicyChecks
{
    public static async Task RunAsync()
    {
        // ALG-30: straight-line, declining-balance with SL switch, partial period, cap at depreciable cost
        Assert(AssetMath.ComputePeriodDepreciation(120_000_000m, 0m, 0m, 12, "straight_line", 0) == 10_000_000m, "Straight-line exact.");
        Assert(AssetMath.ComputePeriodDepreciation(120_000_000m, 0m, 0m, 12, "straight_line", 0, 15, 30) == 5_000_000m, "Partial period exact.");
        Assert(AssetMath.ComputePeriodDepreciation(120_000_000m, 0m, 115_000_000m, 12, "straight_line", 0) == 5_000_000m, "Final period capped at remaining.");
        var dbFirst = AssetMath.ComputePeriodDepreciation(120_000_000m, 0m, 0m, 36, "declining_balance", 0, remainingMonths: 36);
        Assert(dbFirst == 5_000_000m, "Declining balance 1.5x factor for <=48m.");
        // F6 (POSTING-MATRIX): CCDC 10,000,000 over 3 periods -> 3,333,333 + 3,333,333 + 3,333,334 = 10,000,000
        var p1 = AssetMath.ComputePrepaidAllocation(10_000_000m, 0m, 3, 0, 0);
        var p2 = AssetMath.ComputePrepaidAllocation(10_000_000m, p1, 3, 1, 0);
        var p3 = AssetMath.ComputePrepaidAllocation(10_000_000m, p1 + p2, 3, 2, 0);
        Assert(p1 == 3_333_333m && p2 == 3_333_333m && p3 == 3_333_334m && p1 + p2 + p3 == 10_000_000m, "F6 CCDC 3-period exact remainder.");
        var (nbv, gl) = AssetMath.ComputeDisposal(120_000_000m, 70_000_000m, 60_000_000m, 2_000_000m);
        Assert(nbv == 50_000_000m && gl == 8_000_000m, "Disposal NBV & gain/loss exact.");

        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "ast-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new AssetStoreStub();
        var life = new AssetLifecycleService(tx, st, perm, acc, ids, aud, idem);
        var ops = new AssetDepreciationAndDisposalService(tx, st, perm, acc, ids, aud, idem);
        var prep = new PrepaidToolService(tx, st, perm, acc, ids, aud, idem);

        // AST-03 / AST-01 / AST-02: policy & capitalization SoD
        var pol = await life.CreatePolicyAsync("SL-36", "Straight line 36m", "straight_line", 36, "0", new(2026, 1, 1), default);
        await RejectAsync(() => life.ApprovePolicyAsync(pol.Id, 1, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "ast-check"));
        var polAct = await life.ApprovePolicyAsync(pol.Id, 1, default);

        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "ast-check"));
        var fa = await life.CreateAssetAsync(Id(50), "FA-001", "Server rack", "IT", polAct.Id, Id(80), Id(3), "HQ", new(2026, 12, 1), "36000000", "0", 36, "VND", default);
        await RejectAsync(() => ops.RunDepreciationAsync(fa.Id, Id(51), "2026-12", default), "ast.dep.not_depreciable");
        await RejectAsync(() => life.CapitalizeAssetAsync(fa.Id, 1, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "ast-check"));
        var cap = await life.CapitalizeAssetAsync(fa.Id, 1, default);
        Assert(cap.Status == "capitalized", "Independent capitalization succeeded.");

        // AST-04: idempotent depreciation rerun
        var r1 = await ops.RunDepreciationAsync(fa.Id, Id(51), "2026-12", default);
        var r2 = await ops.RunDepreciationAsync(fa.Id, Id(51), "2026-12", default);
        Assert(r1.Id == r2.Id && r1.DepreciationAmount == "1000000", "Depreciation rerun must be idempotent.");

        // AST-06: disposal SoD & block double disposal
        var disp = await ops.CreateDisposalAsync(fa.Id, new(2026, 12, 20), "sale", "40000000", "1000000", false, default);
        await RejectAsync(() => ops.ApproveAndPostDisposalAsync(disp.Id, 1, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "ast-check"));
        var dispPosted = await ops.ApproveAndPostDisposalAsync(disp.Id, 1, default);
        Assert(dispPosted.Status == "posted", "Disposal posted by independent approver.");
        await RejectAsync(() => ops.CreateDisposalAsync(fa.Id, new(2026, 12, 25), "scrap", "0", "0", false, default), "ast.disposal.already_disposed");

        // AST-09: prepaid / CCDC 3-period completion + transition guard
        var ccdc = await prep.CreateAsync(Id(50), "CCDC-01", "Office laptops", "ccdc", Id(3), "Floor 2", new(2026, 12, 1), "10000000", 3, "VND", default);
        var s1 = await prep.AllocatePeriodAsync(ccdc.Id, ccdc.Version, default);
        var s2 = await prep.AllocatePeriodAsync(ccdc.Id, s1.Version, default);
        var s3 = await prep.AllocatePeriodAsync(ccdc.Id, s2.Version, default);
        Assert(s3.Status == "completed" && s3.AllocatedAmount == "10000000" && s3.AllocatedPeriods == 3, "CCDC 242 fully allocated to 0 balance.");
        await RejectAsync(() => prep.TransitionCcdcAsync(ccdc.Id, s3.Version, "returned", default), "ast.prepaid.not_active");
    }
}
