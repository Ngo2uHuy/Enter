using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Tax.Application;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Tax.Contracts;

/// <summary>Deferred TAX-01 (ALG-29) policy checks; chỉ compile trong coding, chạy tại WP-10.</summary>
[Capability("TAX-01")]
internal static class TaxCodePolicyChecks
{
    public static async Task RunAsync()
    {
        var ex = TaxMath.ComputeLine(1000m, 0.08m, "exclusive", 0);
        Assert(ex.NetAmount == 1000m && ex.TaxAmount == 80m && ex.GrossAmount == 1080m, "Exclusive 8% VAT exact.");
        var inc = TaxMath.ComputeLine(1100m, 0.10m, "inclusive", 0);
        Assert(inc.NetAmount == 1000m && inc.TaxAmount == 100m && inc.GrossAmount == 1100m, "Inclusive 10% VAT exact.");
        var doc = TaxMath.ComputeDocumentExclusive([33m, 33m, 34m], 0.08m, 0);
        Assert(doc.Sum(x => x.TaxAmount) == 8m, "Largest remainder sum tie-out.");

        var acc = new ExecutionScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "tax-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var tax = new TaxCodeAdministration(tx, new TaxStoreStub(), perm, acc, ids, aud, idem);

        var vat = await tax.CreateAsync(new("VN", "VAT8", "VAT 8%", "vat_output", "0.08", "exclusive", "per_line", true, "output_vat_payable", new(2026, 1, 1), new(2026, 12, 31), "NQ204/2025"), default);
        await RejectAsync(() => tax.ApproveAsync(vat.Id, 1, default), "iam.sod.same_actor");
        await RejectAsync(() => tax.ResolveEffectiveAsync("VAT8", new(2026, 6, 1), default), "LEGAL_BINDING_NOT_APPROVED");
    }

    private sealed class TaxStoreStub : ITaxCodeStore
    {
        private readonly Dictionary<Guid, TaxCodeDto> _t = [];
        public Task<IReadOnlyList<TaxCodeDto>> ListAsync(DateOnly? dt, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<TaxCodeDto>>(_t.Values.ToList());
        public Task<TaxCodeDto?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult(_t.GetValueOrDefault(id));
        public Task<TaxCodeDto?> FindEffectiveAsync(string c, DateOnly d, CancellationToken ct) => Task.FromResult(_t.Values.FirstOrDefault(x => x.Code == c && x.Status == "approved" && x.EffectiveFrom <= d && (x.EffectiveTo is null || x.EffectiveTo >= d)));
        public Task InsertAsync(TaxCodeDto t, decimal r, CancellationToken ct) { _t[t.Id] = t; return Task.CompletedTask; }
        public Task ApproveAsync(TaxCodeDto t, Guid by, CancellationToken ct) { _t[t.Id] = t with { Status = "approved", ApprovedBy = by, Version = t.Version + 1 }; return Task.CompletedTask; }
    }
}

