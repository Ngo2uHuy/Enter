using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Treasury.Application;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Treasury.Contracts;

/// <summary>Deferred CAS-01..06/11 (SOD-04/SOD-06) policy checks; chỉ compile trong coding.</summary>
[Capability("CAS-01")]
[Capability("CAS-02")]
[Capability("CAS-03")]
[Capability("CAS-04")]
[Capability("CAS-05")]
[Capability("CAS-06")]
[Capability("CAS-11")]
internal static class TreasuryPolicyChecks
{
    public static async Task RunAsync()
    {
        Assert(TreasuryMath.ComputeInterestAccrual(365_000_000m, 0.10m, 30, 365, 0) == 3_000_000m, "Loan interest accrual exact.");

        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "cas-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new CasStoreStub();
        var pay = new TreasuryPaymentService(tx, st, new CasPostStub(), new CasAccountingStub(), perm, acc, ids, aud, idem);
        var recon = new TreasuryReconService(tx, st, perm, acc, ids, aud, idem);
        var batch = new TreasuryBatchAndLoanService(tx, st, perm, new StubStepUp(), acc, ids, aud, idem);

        st.ApInvoices[Id(70)] = new(Id(50), Id(6), "VND", "posted", Id(80), true, 1_000_000m, true);
        await RejectAsync(() => pay.CreatePaymentAsync(Id(50), Id(60), "payment", new(2026, 12, 8), Id(6), Id(70), "VND", "1000000", "Supplier A", "Pay inv", default), "ap.invoice.held");
        st.ApInvoices.Clear();
        var p = await pay.CreatePaymentAsync(Id(50), Id(60), "payment", new(2026, 12, 8), Id(6), null, "VND", "1000000", "Supplier A", "Pay", default);
        await RejectAsync(() => pay.ApprovePaymentAsync(p.Id, 1, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "cas-check"));
        var app = await pay.ApprovePaymentAsync(p.Id, 1, default);
        await RejectAsync(() => pay.ReleasePaymentAsync(p.Id, app.Version, default), "iam.sod.same_actor");
        var exp = await batch.ExportBankPaymentBatchAsync(Id(60), "VCB_CSV", [p.Id], "VND", Id(10), default);
        Assert(exp.Status == "exported_unpaid", "CAS-06 export never auto-marks paid.");

        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "cas-check"));
        var rel = await pay.ReleasePaymentAsync(p.Id, app.Version, default);
        var stmt = await recon.ImportStatementLineAsync(Id(60), new(2026, 12, 8), "FT123", "Pay", "-1000000", "VND", default);
        await RejectAsync(() => recon.MatchStatementLineAsync(stmt.Id, 1, rel.Id, default), "iam.sod.same_actor");
        await TreasuryApPaymentChecks.RunAsync().ConfigureAwait(false);
    }

    internal sealed class CasPostStub : IPostingService
    {
        public Task<PeriodLock> LockPeriodAsync(Guid l, DateOnly d, CancellationToken ct) => Task.FromResult(new PeriodLock(l, Id(51), d, d, "open"));
        public Task<PostingResult> PostAsync(PostingRequest r, CancellationToken ct) => Task.FromResult(new PostingResult(Id(98), "CAS-001", false));
    }

    internal sealed class CasAccountingStub : ITreasuryAccounting
    {
        public Task<SubledgerPostingPlan> PrepareCashPaymentAsync(Guid ledgerId, Guid cashAccountId, string direction, DateOnly paymentDate, string currency, decimal amount, Guid? apInvoiceId, CancellationToken ct)
            => Task.FromResult(new SubledgerPostingPlan("TT99/PM-030/stub", apInvoiceId is not null ? "PM-030" : "PM-050",
                [new PostingLine(Id(93), [], amount, 0m, "Dr"), new PostingLine(Id(94), [], 0m, amount, "Cr")]));
    }
}
