using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Receivables.Application;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Receivables.Contracts;

/// <summary>Deferred AR-01..04 (ALG-14) policy checks; chỉ compile trong coding.</summary>
[Capability("AR-01")]
[Capability("AR-02")]
[Capability("AR-03")]
[Capability("AR-04")]
internal static class ArPolicyChecks
{
    public static async Task RunAsync()
    {
        // ALG-14: payment after as-of cutoff must NOT alter historical aging.
        var invId = Id(100);
        var agingDec = ArAgingMath.ComputeAsOf(Id(5), new(2026, 12, 31),
            [(invId, new(2026, 11, 1), new(2026, 12, 1), 1000m)],
            [(invId, new(2027, 1, 5), 1000m)]);
        Assert(agingDec.Days1To30 == "1000" && agingDec.TotalOpen == "1000", "Payment after cutoff must not alter historical aging.");

        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "ar-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new ArStoreStub();
        var ar = new ArService(tx, st, new PostStub(), perm, acc, ids, aud, idem);
        var notes = new ArNotesAndAgingService(tx, st, perm, acc, ids, aud, idem);

        var inv = await ar.CreateInvoiceAsync(Id(50), Id(5), new(2026, 12, 1), new(2026, 12, 31), "VND", "1", "800", "80", default);
        var rcpt = await ar.CreateReceiptAsync(Id(50), Id(5), new(2026, 12, 10), "VND", "1", "500", "0", default);
        await RejectAsync(() => ar.AllocateReceiptAsync(rcpt.Id, inv.Id, new(2026, 12, 10), "600", "0", default), "ar.alloc.exceeds_unapplied");
        await RejectAsync(() => notes.CreateNoteAsync(inv.Id, "credit_note", new(2026, 12, 15), "900", "0", "Over-credit", default), "ar.note.exceeds_original");
    }

    private sealed class PostStub : IPostingService { public Task<PeriodLock> LockPeriodAsync(Guid l, DateOnly d, CancellationToken ct) => Task.FromResult(new PeriodLock(l, Id(51), d, d, "open")); public Task<PostingResult> PostAsync(PostingRequest r, CancellationToken ct) => Task.FromResult(new PostingResult(Id(99), "AR-001", false)); }
    private sealed class ArStoreStub : IArStore
    {
        private readonly Dictionary<Guid, CustomerInvoiceDto> _i = [];
        private readonly Dictionary<Guid, CustomerReceiptDto> _r = [];
        public Task<IReadOnlyList<CustomerInvoiceDto>> ListInvoicesAsync(Guid? p, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CustomerInvoiceDto>>(_i.Values.ToList());
        public Task<CustomerInvoiceDto?> GetInvoiceAsync(Guid id, CancellationToken ct) => Task.FromResult(_i.GetValueOrDefault(id));
        public Task InsertInvoiceAsync(CustomerInvoiceDto i, decimal s, decimal t, decimal tot, decimal rt, CancellationToken ct) { _i[i.Id] = i; return Task.CompletedTask; }
        public Task UpdateInvoiceAsync(CustomerInvoiceDto i, decimal o, CancellationToken ct) { _i[i.Id] = i with { OpenAmount = o.ToString(System.Globalization.CultureInfo.InvariantCulture), Version = i.Version + 1 }; return Task.CompletedTask; }
        public Task<IReadOnlyList<CustomerReceiptDto>> ListReceiptsAsync(Guid? p, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CustomerReceiptDto>>(_r.Values.ToList());
        public Task<CustomerReceiptDto?> GetReceiptAsync(Guid id, CancellationToken ct) => Task.FromResult(_r.GetValueOrDefault(id));
        public Task InsertReceiptAsync(CustomerReceiptDto r, decimal a, decimal rt, decimal d, CancellationToken ct) { _r[r.Id] = r; return Task.CompletedTask; }
        public Task UpdateReceiptAsync(CustomerReceiptDto r, decimal u, CancellationToken ct) { _r[r.Id] = r with { UnappliedAmount = u.ToString(System.Globalization.CultureInfo.InvariantCulture), Version = r.Version + 1 }; return Task.CompletedTask; }
        public Task InsertAllocationAsync(ReceiptAllocationDto a, decimal amt, decimal d, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<ReceiptAllocationDto>> ListAllocationsForPartyAsync(Guid p, CancellationToken ct) => Task.FromResult<IReadOnlyList<ReceiptAllocationDto>>([]);
        public Task<IReadOnlyList<CustomerNoteDto>> ListNotesAsync(Guid? i, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CustomerNoteDto>>([]);
        public Task<CustomerNoteDto?> GetNoteAsync(Guid id, CancellationToken ct) => Task.FromResult<CustomerNoteDto?>(null);
        public Task InsertNoteAsync(CustomerNoteDto n, decimal a, decimal t, CancellationToken ct) => Task.CompletedTask;
        public Task UpdateNoteAsync(CustomerNoteDto n, CancellationToken ct) => Task.CompletedTask;
    }
}
