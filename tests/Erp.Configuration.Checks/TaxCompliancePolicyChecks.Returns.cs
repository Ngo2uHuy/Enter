using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Tax.Application;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Tax.Contracts;

internal static partial class TaxCompliancePolicyChecks
{
    private static async Task RunReturnsAndPitChecksAsync(IExecutionScopeAccessor acc, StubClock clk, UuidV7Generator ids,
        StubTx tx, StubPerms perm, StubAudit aud, IdempotencyCompletion idem, TaxComplianceStoreStub st)
    {
        var retSvc = new TaxReturnAndRegisterService(tx, st, perm, acc, clk, ids, aud, idem);
        var fctPitSvc = new TaxFctAndPitService(tx, st, new SeqNumStub(), perm, new MaskStub(), acc, ids, aud, idem);

        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "tax-check"));
        var vf = await retSvc.RecordVatFactAsync("output", "ar.invoice", Id(70), "VAT10", new(2026, 12, 8), "2026-12", "10000000", "1000000", true, "VND", default);
        Assert(vf.TaxPeriodKey == "2026-12", "VAT fact recorded.");

        var tr = await retSvc.PrepareReturnAsync("vat", "2026-12", "HTKK-2026", "1000000", "{}", default);
        await RejectAsync(() => retSvc.ApproveReturnAsync(tr.Id, 1, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "tax-check"));
        var trApp = await retSvc.ApproveReturnAsync(tr.Id, 1, default);
        var trExp = await retSvc.ExportReturnAsync(tr.Id, trApp.Version, default);
        Assert(trExp.Status == "exported" && trExp.FiledAt is null, "Export never auto-marks filed.");
        var trFiled = await retSvc.MarkReturnFiledAsync(tr.Id, trExp.Version, "CQT-2026-999", default);
        Assert(trFiled.Status == "filed", "Marked filed with confirmation number.");
        await RejectAsync(() => retSvc.MarkReturnFiledAsync(tr.Id, trFiled.Version, "CQT-DUP", default), "tax.return.already_filed");

        var wht = await retSvc.CalculateWithholdingAsync("pit_irregular", "EMP-EXT-1", new(2026, 12, 8), "10000000", "0.10", "VND", "VN-2026", default);
        Assert(wht.WithheldAmount == "1000000", "Withholding exact.");

        await RejectAsync(() => retSvc.PrepareCitAsync(2026, "annual_final", "100000000", "5000000", null, "0.20", default), "tax.input.invalid");
        var cit = await retSvc.PrepareCitAsync(2026, "annual_final", "100000000", "5000000", "NO_NONCASH_PROOF", "0.20", default);
        Assert(cit.TaxableIncome == "105000000" && cit.CitExpense == "21000000", "CIT taxable & expense exact.");

        var fct = await fctPitSvc.CalculateFctAsync("Foreign Co", "net", "95000000", "0.05", "0.05", "VND", default);
        await RejectAsync(() => fctPitSvc.ApproveFctAsync(fct.Id, 1, default), "iam.sod.same_actor");

        perm.Denied.Add(TaxPermissions.PitCertSensitiveView.Value);
        var cert = await fctPitSvc.IssuePitCertificateAsync("Nguyen Van A", "001090012345", "2026-12", "20000000", "1000000", "VN-PIT-2026", default);
        Assert(cert.RecipientTaxId == "***2345", "PIT certificate tax ID masked by default.");
        var listed = await fctPitSvc.ListPitCertificatesAsync(10, default);
        Assert(listed.Count == 1 && listed[0].RecipientTaxId == "***2345", "Listed PIT cert masked without sensitive permission.");
    }
}
