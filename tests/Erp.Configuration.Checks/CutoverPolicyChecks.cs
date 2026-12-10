using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Cutover.Application;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Cutover.Contracts;

/// <summary>Deferred INT-11 (Q9, PM-120/121, VN-F03) policy checks; chỉ compile trong coding, chạy tại WP-10.</summary>
[Capability("INT-11")]
internal static class CutoverPolicyChecks
{
    public static async Task RunAsync()
    {
        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "cutover-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var svc = new CutoverAdministration(tx, new CutStoreStub(), new StubPost(), perm, new StubStepUp(), acc, clk, ids, aud, idem);

        // VN-F03: unbalanced GL rejected; detail mismatch rejected; balanced + reconciled passes; independent approver enforced.
        await RejectAsync(() => svc.ImportGlOpeningAsync(new(Id(50), new(2026, 1, 1), "h1", "8000", "7500", null), default), "int.cutover.gl_unbalanced");
        var batch = await svc.ImportGlOpeningAsync(new(Id(50), new(2026, 1, 1), "h1", "8000", "8000", null), default);
        await svc.AddDetailItemAsync(new(batch.Id, "AR", "131", "CUST-1", "0", "2000", "VND"), default);
        await svc.AddDetailItemAsync(new(batch.Id, "AP", "331", "SUPP-1", "0", "1500", "VND"), default);
        await svc.AddDetailItemAsync(new(batch.Id, "INV", "156", "SKU-1", "10", "1000", "VND"), default);

        await RejectAsync(() => svc.ReconcileAsync(batch.Id, 1, new Dictionary<string, decimal> { ["131"] = 2500m, ["331"] = 1500m, ["156"] = 1000m }, default), "int.cutover.control_mismatch");
        var rec = await svc.ReconcileAsync(batch.Id, 1, new Dictionary<string, decimal> { ["131"] = 2000m, ["331"] = 1500m, ["156"] = 1000m }, default);
        Assert(rec.Reconciled && rec.Status == "reconciled", "VN-F03 control reconciliation must succeed.");
        await RejectAsync(() => svc.ApproveAsync(batch.Id, rec.Version, default), "iam.sod.same_actor");
    }

    private sealed class StubPost : IPostingService
    {
        public Task<PeriodLock> LockPeriodAsync(Guid l, DateOnly d, CancellationToken ct) => Task.FromResult(new PeriodLock(l, Id(51), d, d, "open"));
        public Task<PostingResult> PostAsync(PostingRequest r, CancellationToken ct) => Task.FromResult(new PostingResult(Id(99), "OB-001", false));
    }

    private sealed class CutStoreStub : ICutoverStore
    {
        private readonly Dictionary<Guid, CutoverBatchDto> _b = [];
        private readonly List<CutoverDetailItemDto> _d = [];
        public Task<IReadOnlyList<CutoverBatchDto>> ListBatchesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CutoverBatchDto>>(_b.Values.ToList());
        public Task<CutoverBatchDto?> GetBatchAsync(Guid id, CancellationToken ct) => Task.FromResult(_b.GetValueOrDefault(id));
        public Task<long> GetLatestRevisionAsync(Guid lid, CancellationToken ct) => Task.FromResult(0L);
        public Task InsertBatchAsync(CutoverBatchDto b, decimal d, decimal c, CancellationToken ct) { _b[b.Id] = b; return Task.CompletedTask; }
        public Task UpdateBatchAsync(CutoverBatchDto b, CancellationToken ct) { _b[b.Id] = b with { Version = b.Version + 1 }; return Task.CompletedTask; }
        public Task<IReadOnlyList<CutoverDetailItemDto>> ListDetailsAsync(Guid bid, CancellationToken ct) => Task.FromResult<IReadOnlyList<CutoverDetailItemDto>>(_d.Where(x => x.BatchId == bid).ToList());
        public Task InsertDetailAsync(CutoverDetailItemDto i, decimal q, decimal a, CancellationToken ct) { _d.Add(i); return Task.CompletedTask; }
    }
}
