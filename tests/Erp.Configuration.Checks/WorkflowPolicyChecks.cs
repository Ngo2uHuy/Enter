using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Workflow.Application;
using Erp.Core.Modules.Workflow.Contracts;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Workflow.Contracts;

/// <summary>Deferred WFL-01/02/04 policy checks; chỉ compile trong coding, chạy tại WP-10.</summary>
[Capability("WFL-01")]
[Capability("WFL-02")]
[Capability("WFL-04")]
internal static class WorkflowPolicyChecks
{
    public static async Task RunAsync()
    {
        var (v1, l1) = WorkflowMath.EvaluateThresholds(50_000_000m, 1m, 0m, 50_000_000m, 500_000_000m);
        var (_, l2) = WorkflowMath.EvaluateThresholds(50_000_001m, 1m, 0m, 50_000_000m, 500_000_000m);
        var (_, l3) = WorkflowMath.EvaluateThresholds(600_000_000m, 1m, 0m, 50_000_000m, 500_000_000m);
        Assert(v1 == 50_000_000m && l1 == 1 && l2 == 2 && l3 == 3, "N1/N2 thresholds yield 1/2/3 levels.");

        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "wfl-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var cur = new StubCurrency(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new WflStoreStub();
        var polSvc = new ApprovalPolicyAdministration(tx, st, cur, perm, acc, ids, aud, idem);
        var delSvc = new ApprovalDelegationAdministration(tx, st, cur, perm, acc, clk, ids, aud, idem);
        var wflSvc = new ApprovalWorkflowService(tx, st, perm, new StubStepUp(), acc, clk, ids, aud, idem);

        await RejectAsync(() => polSvc.ProposeAsync(new("journal", "VND", "100", "50000000", "500000000", "KTT", "GD", "L3", true, "N0>0"), default), "wfl.policy.n0_must_be_zero");
        var pol = await polSvc.ProposeAsync(new("journal", "VND", "0", "50000000", "500000000", "KTT", "GD", "L3", true, "Std"), default);
        await RejectAsync(() => polSvc.ApproveAsync(pol.Id, 1, default), "iam.sod.same_actor");
        await RejectAsync(() => delSvc.CreateAsync(new(Id(4), ["journal"], "50000000", "VND", null, 31, "Long"), default), "wfl.delegation.duration_exceeded");
        await RejectAsync(() => delSvc.CreateAsync(new(Id(3), ["journal"], "50000000", "VND", null, 7, "Self"), default), "wfl.delegation.self_forbidden");
        var del = await delSvc.CreateAsync(new(Id(4), ["journal"], "50000000", "VND", null, 7, "Leave"), default);

        var req = await wflSvc.SubmitAsync(new("journal", Id(90), 1, "sum1", "20000000", "VND", "1", "Submit"), default);
        await RejectAsync(() => wflSvc.DecideAsync(new(req.Id, 1, 1, "sum1", "Self", null), true, Id(10), default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "wfl-check"));
        await RejectAsync(() => wflSvc.DecideAsync(new(req.Id, 1, 1, "sum1", "Via maker del", del.Id), true, Id(10), default), "iam.sod.same_actor");
        await RejectAsync(() => wflSvc.DecideAsync(new(req.Id, 1, 1, "sum1", "", null), false, Id(10), default), "platform.validation.failed");
    }
}
