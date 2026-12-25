using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Payables.Application;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Payables.Contracts;

/// <summary>Deferred AP-01..05/09/10 policy checks; chỉ compile trong coding.</summary>
[Capability("AP-01")]
[Capability("AP-02")]
[Capability("AP-03")]
[Capability("AP-04")]
[Capability("AP-05")]
[Capability("AP-09")]
[Capability("AP-10")]
internal static class ApPolicyChecks
{
    public static async Task RunAsync()
    {
        Assert(ApComplianceRules.EvaluateInboundDeductibility("active", "cash", 5_000_000m) == "non_deductible_cash_threshold", "Cash >= 5M flagged.");
        Assert(ApComplianceRules.EvaluateInboundDeductibility("active", "bank_transfer", 50_000_000m) == "deductible", "Bank transfer deductible.");
        Assert(ApComplianceRules.EvaluateInboundDeductibility("suspended", "bank_transfer", 1_000_000m) == "non_deductible_seller_invalid", "Suspended MST blocked.");

        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "ap-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new ApStoreStub();
        var ap = new ApInvoiceService(tx, st, new PostStub(), new ApAccountingStub(), perm, acc, ids, aud, idem);
        var adv = new ApAdvanceService(tx, st, perm, acc, ids, aud, idem);

        var held = await ap.CreateInvoiceAsync(Id(50), Id(6), "INV-99", new(2026, 12, 1), new(2026, 12, 31), "VND", "1", "1000", "100", "exception_hold", default);
        await RejectAsync(() => ap.PostInvoiceAsync(held.Id, 1, null, default), "ap.invoice.held");
        await RejectAsync(() => ap.SetHoldAsync(held.Id, 1, false, "Self release", default), "iam.sod.same_actor");

        st.HasOverdue = true;
        await RejectAsync(() => adv.CreateAdvanceAsync(Id(50), Id(3), new(2026, 12, 8), new(2026, 12, 20), "VND", "1000000", "Travel", default), "ap.advance.overdue_exists");
        st.HasOverdue = false;
        var a1 = await adv.CreateAdvanceAsync(Id(50), Id(3), new(2026, 12, 8), new(2026, 12, 20), "VND", "1000000", "Travel", default);
        await RejectAsync(() => adv.ApproveAdvanceAsync(a1.Id, 1, default), "iam.sod.same_actor");
    }

    private sealed class PostStub : IPostingService { public Task<PeriodLock> LockPeriodAsync(Guid l, DateOnly d, CancellationToken ct) => Task.FromResult(new PeriodLock(l, Id(51), d, d, "open")); public Task<PostingResult> PostAsync(PostingRequest r, CancellationToken ct) => Task.FromResult(new PostingResult(Id(99), "AP-001", false)); }
    private sealed class ApAccountingStub : IApInvoiceAccounting
    {
        public Task<SubledgerPostingPlan> PrepareApInvoiceAsync(Guid ledgerId, DateOnly invoiceDate, string currency, decimal exchangeRate, decimal subtotal, decimal tax, IReadOnlyList<ApInvoiceLineBasis> lines, CancellationToken ct)
            => Task.FromResult(new SubledgerPostingPlan("TT99/PM-022/stub", "PM-022",
                [new PostingLine(Id(91), [], subtotal + tax, 0m, "GRNI+VAT"), new PostingLine(Id(92), [], 0m, subtotal + tax, "AP")]));
    }
}
