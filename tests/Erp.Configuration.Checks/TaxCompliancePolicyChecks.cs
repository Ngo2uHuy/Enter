using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Tax.Application;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Numbering;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Tax.Contracts;

/// <summary>Deferred TAX-02..06/09..12 policy checks; chỉ compile trong coding (SEQ-01).</summary>
[Capability("TAX-02")]
[Capability("TAX-03")]
[Capability("TAX-04")]
[Capability("TAX-05")]
[Capability("TAX-06")]
[Capability("TAX-09")]
[Capability("TAX-10")]
[Capability("TAX-11")]
[Capability("TAX-12")]
internal static partial class TaxCompliancePolicyChecks
{
    public static async Task RunAsync()
    {
        var (gCit, gVat) = TaxExtendedMath.ComputeFct(100_000_000m, 0.05m, 0.05m, "gross", 0);
        Assert(gCit == 5_000_000m && gVat == 5_000_000m, "FCT gross exact.");
        var (nCit, nVat) = TaxExtendedMath.ComputeFct(95_000_000m, 0.05m, 0.05m, "net", 0);
        Assert(nCit == 5_000_000m && nVat == 5_263_158m, "FCT net gross-up exact.");
        var pit = TaxExtendedMath.ComputeProgressivePit(15_000_000m, [new(10_000_000m, 0.05m), new(30_000_000m, 0.10m)], 0);
        Assert(pit == 1_000_000m, "ALG-31 progressive PIT exact.");

        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "tax-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new TaxComplianceStoreStub();

        await RunEinvoiceChecksAsync(acc, ids, tx, perm, aud, idem, st).ConfigureAwait(false);
        await RunReturnsAndPitChecksAsync(acc, clk, ids, tx, perm, aud, idem, st).ConfigureAwait(false);
    }

    private static async Task RunEinvoiceChecksAsync(IExecutionScopeAccessor acc, UuidV7Generator ids, StubTx tx,
        StubPerms perm, StubAudit aud, IdempotencyCompletion idem, TaxComplianceStoreStub st)
    {
        var seriesSvc = new TaxEinvoiceSeriesService(tx, st, perm, acc, ids, aud, idem);
        var issueSvc = new TaxEinvoiceIssueService(tx, st, perm, new StubStepUp(), acc, ids, aud, idem);
        var corrSvc = new TaxEinvoiceCorrectionService(tx, st, perm, acc, ids, aud, idem);

        var ser = await seriesSvc.CreateSeriesAsync("VNPT", "1", "C26TAA", true, false, "QD1233", new(2026, 7, 1), default);
        await RejectAsync(() => seriesSvc.ApproveSeriesAsync(ser.Id, 1, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "tax-check"));
        var activeSer = await seriesSvc.ApproveSeriesAsync(ser.Id, 1, default);
        Assert(activeSer.Status == "active" && activeSer.NumberingOwner == "provider", "Provider-owned series activated.");

        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "tax-check"));
        var doc = await issueSvc.IssueAsync(activeSer.Id, Id(70), "REQ-001", "TM/CK", false, "11000000", "1000000", Id(10), default);
        Assert((await issueSvc.IssueAsync(activeSer.Id, Id(70), "REQ-001", "TM/CK", false, "11000000", "1000000", Id(10), default)).Id == doc.Id, "Idempotent e-invoice.");
        await RejectAsync(() => issueSvc.ReconcileProviderStatusAsync(doc.Id, 1, "issued", null, null, default), "tax.einvoice.number_required");
        var issued = await issueSvc.ReconcileProviderStatusAsync(doc.Id, 1, "issued", "0000001", "M1-26-ABC", default);
        Assert(issued.Status == "issued" && issued.ProviderInvoiceNo == "0000001", "Q18 provider number saved.");

        await RejectAsync(() => corrSvc.CreateAsync(issued.Id, "void", "Cancel", "0", default), "tax.einvoice.invalid_correction");
        var c1 = await corrSvc.CreateAsync(issued.Id, "adjust", "Fix qty", "-100000", default);
        await RejectAsync(() => corrSvc.CreateAsync(issued.Id, "replace", "Switch", "0", default), "tax.einvoice.method_locked");
        await RejectAsync(() => corrSvc.ApproveAsync(c1.Id, 1, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "tax-check"));
        Assert((await corrSvc.ApproveAsync(c1.Id, 1, default)).Status == "approved", "SOD-11 approval.");

        var posSer = await seriesSvc.CreateSeriesAsync("VNPT", "1", "M26TAA", true, true, "QD1233", new(2026, 7, 1), default);
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "tax-check"));
        var posActive = await seriesSvc.ApproveSeriesAsync(posSer.Id, 1, default);
        var posDoc = await issueSvc.IssueAsync(posActive.Id, Id(71), "REQ-POS-1", "TM", false, "500000", "50000", Id(10), default);
        await RejectAsync(() => corrSvc.CreateAsync(posDoc.Id, "adjust", "POS replace only", "-10000", default), "tax.einvoice.replace_required");
    }

    private sealed class SeqNumStub : INumberingService
    {
        private long _n;
        public Task<DocumentNumber> NextAsync(NumberingRequest r, CancellationToken ct) => Task.FromResult(new DocumentNumber(r.DocType, r.Series, r.PeriodKey, ++_n, $"{r.Series}-{_n:D6}"));
    }

    private sealed class MaskStub : IFieldMaskingService
    {
        public string? Mask(string? v, string strategy) => string.IsNullOrEmpty(v) ? v : v.Length <= 4 ? "***" : "***" + v[^4..];
        public Task<string?> ApplyAsync(string fieldKey, string? value, CancellationToken ct) => Task.FromResult(Mask(value, "last4"));
    }
}
