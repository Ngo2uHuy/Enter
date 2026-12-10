using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Document.Application;
using Erp.Core.Modules.Document.Contracts;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Document.Contracts;

/// <summary>Deferred DOC-01..04/06 policy checks; chỉ compile trong coding, chạy tại WP-10.</summary>
[Capability("DOC-01")]
[Capability("DOC-02")]
[Capability("DOC-03")]
[Capability("DOC-04")]
[Capability("DOC-06")]
internal static class DocumentPolicyChecks
{
    public static async Task RunAsync()
    {
        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "doc-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new DocStoreStub();
        var files = new DocumentFileAdministration(tx, st, perm, acc, clk, ids, aud, idem);
        var tpls = new DocumentTemplateAdministration(tx, st, perm, acc, clk, ids, aud, idem);
        var collab = new DocumentCollaborationService(tx, st, perm, acc, clk, ids, aud, idem);
        var sign = new DocumentSigningAdministration(tx, st, perm, new StubStepUp(), acc, clk, ids, aud, idem);

        await RejectAsync(() => files.UploadAsync(new("journal", Id(10), false, "big.pdf", "application/pdf", DocumentGuards.MaxFileSizeBytes + 1, "a", "s3://b/big", "normal"), default), "doc.file.oversize");
        var bad = await files.UploadAsync(new("journal", Id(10), false, "bad.exe", "application/octet-stream", 100, "a", "s3://b/bad", "normal"), default);
        Assert(bad.ScanStatus == "quarantined", "Executable quarantined.");
        await RejectAsync(() => files.GetForDownloadAsync(bad.Id, default), "doc.file.quarantined");
        var posted = await files.UploadAsync(new("journal", Id(11), true, "inv.pdf", "application/pdf", 100, "b", "s3://b/inv", "normal"), default);
        await RejectAsync(() => files.SoftDeleteAsync(posted.Id, 1, "Cleanup", default), "doc.file.posted_delete_forbidden");

        var tpl = await tpls.CreateTemplateAsync(new("INV01", "Invoice", "invoice", "vi-VN", "<html>v1</html>"), default);
        await tpls.ActivateTemplateAsync(tpl.Id, 1, default);
        var snap = await tpls.IssueSnapshotAsync(new("invoice", Id(20), tpl.Id, "<pdf/>", "s3://b/s1"), default);
        var copy = await tpls.ReprintAsync(snap.Id, 1, default);
        Assert(copy.IsCopyWatermark && copy.CopyCount == 1 && copy.TemplateVersion == tpl.VersionNo, "Reprint keeps snapshot and marks copy.");

        perm.Denied.Add(DocumentPermissions.SearchRestrictedView.Value);
        st.Hits.Add(new("file", Id(30), "journal", Id(10), "secret.pdf", "pdf", "restricted", clk.UtcNow));
        st.Hits.Add(new("file", Id(31), "journal", Id(10), "public.pdf", "pdf", "normal", clk.UtcNow));
        var hits = await collab.SearchAsync("pdf", 20, default);
        Assert(hits.Count == 1 && hits[0].Classification == "normal", "Restricted files must not leak.");
        await RejectAsync(() => sign.RegisterCertificateAsync(new("VNPT_SMARTCA", "S1", "Co", "VNPT", "-----BEGIN PRIVATE KEY-----", Id(3), clk.UtcNow, clk.UtcNow.AddDays(30)), default), "doc.sign.plaintext_key_forbidden");
    }
}
