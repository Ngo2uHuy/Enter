using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Payables.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Payables.Application;

[Capability("AP-01")]
[Capability("AP-02")]
[Capability("AP-03")]
[Capability("AP-04")]
[Capability("AP-05")]
public sealed class ApInvoiceService(ITransactionRunner transactions, IApStore store, IPostingService posting,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<SupplierInvoiceDto>> ListInvoicesAsync(Guid? partyId, int limit, CancellationToken ct)
        => ReadAsync(ApPermissions.InvoiceView, c => store.ListInvoicesAsync(partyId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<SupplierInvoiceDto> CreateInvoiceAsync(Guid ledgerId, Guid partyId, string supplierInvNo, DateOnly invDate, DateOnly dueDate, string currency, string rateText, string subText, string taxText, string matchStatus, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || partyId == Guid.Empty || dueDate < invDate) throw Invalid("dueDate", "Invalid.");
        var no = Text(supplierInvNo, "supplierInvoiceNo", 64);
        if (matchStatus is not ("matched" or "exception_hold" or "exception_approved")) throw Invalid("matchStatus", "Invalid.");
        if (!DecimalText.TryParse(rateText, 12, 20, out var rate) || rate <= 0m || !DecimalText.TryParse(subText, 8, 20, out var sub) || sub < 0m || !DecimalText.TryParse(taxText, 8, 20, out var tax) || tax < 0m) throw Invalid("amount", "Invalid.");
        var tot = sub + tax;
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.InvoiceCreate, ct).ConfigureAwait(false);
            var held = matchStatus == "exception_hold";
            var dto = new SupplierInvoiceDto(ids.NewId(), ledgerId, partyId, no, invDate, dueDate, currency.Trim().ToUpperInvariant(), DecimalText.Format(rate), DecimalText.Format(sub), DecimalText.Format(tax), DecimalText.Format(tot), DecimalText.Format(tot), matchStatus, held, held ? "3-way match exception" : null, "draft", null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertInvoiceAsync(dto, sub, tax, tot, rate, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ap.invoice.created", "ap.invoice", dto.Id, "AP-01", no), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ap.invoice", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<SupplierInvoiceDto> PostInvoiceAsync(Guid id, long expectedVersion, IReadOnlyList<PostingLine>? lines, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.InvoicePost, ct).ConfigureAwait(false);
            var cur = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.IsHeld || cur.MatchStatus == "exception_hold")
                throw new ErpException(new ErpError("ap.invoice.held", ErrorKind.Conflict, "Invoice on match/dispute hold cannot be posted (AP-01/AP-02)."));
            Guid? jid = null;
            if (lines is { Count: >= 2 })
            {
                await posting.LockPeriodAsync(cur.LedgerId, cur.InvoiceDate, ct).ConfigureAwait(false);
                var res = await posting.PostAsync(new PostingRequest(cur.LedgerId, cur.InvoiceDate, new PostingSourceKey("ap.invoice", cur.Id, cur.Version, "post"), $"AP Invoice {cur.SupplierInvoiceNo}", "ap-v1", lines), ct).ConfigureAwait(false);
                jid = res.JournalId;
            }
            var open = DecimalText.TryParse(cur.OpenAmount, 8, 20, out var o) ? o : 0m;
            var next = cur with { State = "posted", JournalId = jid };
            await store.UpdateInvoiceAsync(next, open, ct).ConfigureAwait(false);
            var saved = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ap.invoice.posted", "ap.invoice", id, "AP-01", cur.SupplierInvoiceNo), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ap.invoice", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<SupplierInvoiceDto> SetHoldAsync(Guid id, long expectedVersion, bool hold, string reason, CancellationToken cancellationToken)
    {
        var r = Text(reason, "reason", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(hold ? ApPermissions.HoldApply : ApPermissions.HoldRelease, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (!hold && cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Invoice creator cannot release hold (AP-02)."));
            var open = DecimalText.TryParse(cur.OpenAmount, 8, 20, out var o) ? o : 0m;
            var next = cur with { IsHeld = hold, HoldReason = hold ? r : null, MatchStatus = hold ? "exception_hold" : "exception_approved" };
            await store.UpdateInvoiceAsync(next, open, ct).ConfigureAwait(false);
            var saved = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry(hold ? "ap.hold.applied" : "ap.hold.released", "ap.invoice", id, "AP-02", r), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ap.invoice", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<SupplierPrepaymentDto>> ListPrepaymentsAsync(Guid? partyId, int limit, CancellationToken ct)
        => ReadAsync(ApPermissions.PrepaymentView, c => store.ListPrepaymentsAsync(partyId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<SupplierPrepaymentDto> CreatePrepaymentAsync(Guid ledgerId, Guid partyId, DateOnly date, string currency, string amountText, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || partyId == Guid.Empty) throw Invalid("partyId", "Required.");
        if (!DecimalText.TryParse(amountText, 8, 20, out var amt) || amt <= 0m) throw Invalid("amount", "> 0.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.PrepaymentCreate, ct).ConfigureAwait(false);
            var dto = new SupplierPrepaymentDto(ids.NewId(), ledgerId, partyId, date, currency.Trim().ToUpperInvariant(), DecimalText.Format(amt), DecimalText.Format(amt), "draft", null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertPrepaymentAsync(dto, amt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ap.prepayment.created", "ap.prepayment", dto.Id, "AP-03", "Prepayment"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ap.prepayment", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<SupplierPrepaymentDto> ApplyPrepaymentAsync(Guid prepaymentId, long prepVersion, Guid invoiceId, string applyAmountText, CancellationToken cancellationToken)
    {
        if (!DecimalText.TryParse(applyAmountText, 8, 20, out var amt) || amt <= 0m) throw Invalid("amount", "> 0.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.PrepaymentApply, ct).ConfigureAwait(false);
            var prep = await store.GetPrepaymentAsync(prepaymentId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("prepayment"));
            if (prep.Version != prepVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            var inv = await store.GetInvoiceAsync(invoiceId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            var rem = DecimalText.TryParse(prep.RemainingAmount, 8, 20, out var r) ? r : 0m;
            var open = DecimalText.TryParse(inv.OpenAmount, 8, 20, out var o) ? o : 0m;
            if (amt > rem || amt > open) throw new ErpException(new ErpError("ap.prepayment.exceeds_balance", ErrorKind.Conflict, "Apply exceeds remaining prepayment or invoice open amount (AP-03)."));
            await store.UpdatePrepaymentAsync(prep, rem - amt, ct).ConfigureAwait(false);
            await store.UpdateInvoiceAsync(inv, open - amt, ct).ConfigureAwait(false);
            var saved = await store.GetPrepaymentAsync(prepaymentId, ct).ConfigureAwait(false) ?? prep with { RemainingAmount = DecimalText.Format(rem - amt), Version = prep.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ap.prepayment.applied", "ap.prepayment", prepaymentId, "AP-03", $"Applied {DecimalText.Format(amt)}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ap.prepayment", prepaymentId, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<SupplierNoteDto>> ListNotesAsync(Guid? invoiceId, int limit, CancellationToken ct)
        => ReadAsync(ApPermissions.NoteView, c => store.ListNotesAsync(invoiceId, Math.Clamp(limit, 1, 100), c), ct);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ap.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ap.input.invalid", m));
}
