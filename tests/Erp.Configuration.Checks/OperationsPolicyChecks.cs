using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Operations;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Configuration.Checks;

/// <summary>Deferred GRC-09, INT-01, OPS-02/03/04/06/08, UXD-03/12 checks; chỉ compile (SEQ-01).</summary>
[Capability("GRC-09")]
[Capability("INT-01")]
[Capability("OPS-02")]
[Capability("OPS-03")]
[Capability("OPS-04")]
[Capability("OPS-06")]
[Capability("OPS-08")]
[Capability("UXD-03")]
[Capability("UXD-12")]
internal static class OperationsPolicyChecks
{
    public static async Task RunAsync()
    {
        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForTenant(new(Id(1)), new(Id(3)), "ops-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new OperationsStoreStub();
        var priv = new PrivacyGovernanceService(tx, st, perm, acc, clk, ids, aud, idem);
        var imp = new DataImportAndOutboxService(tx, st, perm, acc, ids, aud, idem);
        var bq = new PlatformBackupAndQuotaService(tx, st, perm, acc, ids, aud, idem);
        var rs = new PlatformResilienceAndSecurityService(tx, st, perm, acc, clk, ids, aud, idem);
        var ux = new WorkspaceAndOnboardingService(tx, st, perm, acc, aud, idem);

        // GRC-09: consent proof, DSR preserves statutory finance + independent approval
        var con = await priv.RecordConsentAsync("emp:1001", "payroll_processing", "v1", true, default);
        Assert(con.ProofHash.Length == 64, "Consent SHA-256 proof recorded.");
        var dsr = await priv.CreateDsrAsync("DSR-01", "emp:1001", "erase", 72, default);
        Assert(dsr.PreservesStatutoryFinance, "DSR must preserve statutory accounting records.");
        await RejectAsync(() => priv.ApproveDsrAsync(dsr.Id, dsr.Version, "Anonymized", default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForTenant(new(Id(1)), new(Id(4)), "ops-check"));
        Assert((await priv.ApproveDsrAsync(dsr.Id, dsr.Version, "Anonymized", default)).Status == "approved", "Independent DSR approval.");

        // INT-01: dry-run with errors blocks commit
        var badImp = await imp.DryRunAsync("party", "TPL-PARTY", "parties.csv", "abc123", 10, 2, "[{\"row\":2}]", default);
        await RejectAsync(() => imp.CommitAsync(badImp.Id, badImp.Version, default), "int.import.has_errors");
        var okImp = await imp.DryRunAsync("party", "TPL-PARTY", "parties-ok.csv", "def456", 10, 0, "[]", default);
        Assert((await imp.CommitAsync(okImp.Id, okImp.Version, default)).Status == "committed", "Clean dry-run commits.");

        // OPS-03 / OPS-06 / OPS-08: two-person restore, failover fencing, time-bound security exception
        acc.Set(ExecutionScope.ForTenant(new(Id(1)), new(Id(3)), "ops-check"));
        var res = await bq.RequestRestoreAsync("bk-2026-12-08", clk.UtcNow, "sha256-bk", default);
        await RejectAsync(() => bq.ApproveRestoreAsync(res.Id, res.Version, default), "iam.sod.same_actor");
        var fo = await rs.RequestFailoverAsync("cell-vn-01", "hcm-dr", "dr_region", 300, 3600, default);
        await RejectAsync(() => rs.ApproveFailoverAsync(fo.Id, fo.Version, default), "iam.sod.same_actor");
        st.Sec[Id(99)] = new(Id(99), "sca", "sbom-v1", 1, null, null, "blocked", Id(3), null, 1);
        await RejectAsync(() => rs.ApproveSecurityExceptionAsync(Id(99), 1, "Mitigated", 14, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForTenant(new(Id(1)), new(Id(4)), "ops-check"));
        Assert((await bq.ApproveRestoreAsync(res.Id, res.Version, default)).Status == "approved", "Two-person restore approval.");
        Assert((await rs.ApproveFailoverAsync(fo.Id, fo.Version, default)).Status == "approved", "Independent failover approval.");
        Assert((await rs.ApproveSecurityExceptionAsync(Id(99), 1, "Mitigated", 14, default)).Status == "exception_approved", "Independent security exception.");

        // UXD-03 / UXD-12: company-scoped user preferences
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "ux-check"));
        var pref = await ux.SaveMyPreferencesAsync("compact", "[\"finance/journals\"]", "[\"company\",\"coa\"]", default);
        Assert(pref.Density == "compact" && pref.Version == 1, "Workspace preference saved.");
    }
}
