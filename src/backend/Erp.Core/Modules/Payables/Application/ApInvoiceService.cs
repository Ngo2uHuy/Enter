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
public sealed class ApInvoiceService(ITransactionRunner transactions, IApStore store, IPostingService posting, IApInvoiceAccounting accounting,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<SupplierInvoiceDto>> ListInvoicesAsync(Guid? partyId, int limit, CancellationToken ct)
        => ReadAsync(ApPermissions.InvoiceView, c => store.ListInvoicesAsync(partyId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<SupplierInvoiceDto> GetInvoiceAsync(Guid id, CancellationToken ct)
        => ReadAsync(ApPermissions.InvoiceView, async c => await store.GetInvoiceAsync(id, c).ConfigureAwait(false)
            ?? throw new ErpException(PlatformErrors.NotFound("ap invoice")), ct);

    public Task<SupplierInvoiceDto> CreateInvoiceAsync(Guid ledgerId, Guid partyId, string supplierInvNo, DateOnly invDate, DateOnly dueDate, string currency, string rateText, string subText, string taxText, string matchStatus, CancellationToken cancellationToken, IReadOnlyList<SupplierInvoiceLineInput>? inputs = null)
    {
        if (ledgerId == Guid.Empty || partyId == Guid.Empty || dueDate < invDate) throw Invalid("dueDate", "Invalid.");
        var no = Text(supplierInvNo, "supplierInvoiceNo", 64);
        if (matchStatus is not ("matched" or "exception_hold" or "exception_approved")) throw Invalid("matchStatus", "Invalid.");
        if (!DecimalText.TryParse(rateText, 12, 20, out var rate) || rate <= 0m || !DecimalText.TryParse(subText, 8, 20, out var sub) || sub < 0m || !DecimalText.TryParse(taxText, 8, 20, out var tax) || tax < 0m) throw Invalid("amount", "Invalid.");
        var tot = sub + tax;
        var invoiceLines = ValidateLines(inputs, sub, tax);
        if (!DecimalText.TryParse(DecimalText.Format(tot), 8, 20, out _)) throw Invalid("amount", "Invoice total exceeds storage range.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.InvoiceCreate, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
                return await store.GetInvoiceAsync(ReplayId(replay.ResourceId), ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            // Legacy clients may still send matchStatus; it never grants matching or override authority.
            var dto = new SupplierInvoiceDto(ids.NewId(), ledgerId, partyId, no, invDate, dueDate, currency.Trim().ToUpperInvariant(), DecimalText.Format(rate), DecimalText.Format(sub), DecimalText.Format(tax), DecimalText.Format(tot), DecimalText.Format(tot), "exception_hold", false, null, "draft", null, scopes.Current.RequiredUser.Value, null, 1) { Lines = invoiceLines };
            await store.InsertInvoiceAsync(dto, sub, tax, tot, rate, ct).ConfigureAwait(false);
            await store.InsertInvoiceLinesAsync(dto.Id, invoiceLines, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ap.invoice.created", "ap.invoice", dto.Id, "AP-01", no), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ap.invoice", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<SupplierInvoiceDto> SubmitInvoiceAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.InvoiceSubmit, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
                return await store.GetInvoiceAsync(ReplayId(replay.ResourceId), ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            await store.LockInvoiceSourcesAsync(id, ct).ConfigureAwait(false);
            var cur = await store.LockInvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State != "draft") throw Invalid("state", "Only a draft invoice can be submitted.");
            if (cur.IsHeld || !cur.MatchReady)
                throw new ErpException(new ErpError("ap.invoice.held", ErrorKind.Conflict, "Current source match and dispute release are required before submit."));
            var open = DecimalText.TryParse(cur.OpenAmount, 8, 20, out var o) ? o : 0m;
            var next = cur with { State = "submitted" };
            await store.UpdateInvoiceAsync(next, open, ct).ConfigureAwait(false);
            var saved = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ap.invoice.submitted", "ap.invoice", id, "AP-01", cur.SupplierInvoiceNo), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ap.invoice", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<SupplierInvoiceDto> ApproveInvoiceAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.InvoiceApprove, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
                return await store.GetInvoiceAsync(ReplayId(replay.ResourceId), ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            var actor = scopes.Current.RequiredUser.Value;
            await store.LockInvoiceSourcesAsync(id, ct).ConfigureAwait(false);
            var cur = await store.LockInvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State != "submitted") throw Invalid("state", "Only a submitted invoice can be approved.");
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Invoice maker cannot self-approve (AP-01)."));
            if (cur.IsHeld || !cur.MatchReady)
                throw new ErpException(new ErpError("ap.invoice.held", ErrorKind.Conflict, "Current source match and dispute release are required before approval."));
            var open = DecimalText.TryParse(cur.OpenAmount, 8, 20, out var o) ? o : 0m;
            var next = cur with { State = "approved", ApprovedBy = actor };
            await store.UpdateInvoiceAsync(next, open, ct).ConfigureAwait(false);
            var saved = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ap.invoice.approved", "ap.invoice", id, "AP-01", cur.SupplierInvoiceNo), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ap.invoice", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<SupplierInvoiceDto> PostInvoiceAsync(Guid id, long expectedVersion, IReadOnlyList<PostingLine>? lines, CancellationToken cancellationToken)
        => transactions.ExecuteAsync<SupplierInvoiceDto>(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.InvoicePost, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
                return await store.GetInvoiceAsync(ReplayId(replay.ResourceId), ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            var cur = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            await posting.LockPeriodAsync(cur.LedgerId, cur.InvoiceDate, ct).ConfigureAwait(false);
            await store.LockInvoiceSourcesAsync(id, ct).ConfigureAwait(false);
            cur = await store.LockInvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State is not ("draft" or "submitted" or "approved") || cur.JournalId is not null)
                throw new ErpException(new ErpError("ap.invoice.invalid_state", ErrorKind.Conflict, "Only an unposted invoice can be posted."));
            if (cur.IsHeld || !cur.MatchReady)
                throw new ErpException(new ErpError("ap.invoice.held", ErrorKind.Conflict, "Current source match and dispute release are required."));
            // PM-022 authoritative policy: caller-supplied posting lines are ignored; server resolves GRNI, variance, VAT and AP control.
            if (!DecimalText.TryParse(cur.ExchangeRate, 12, 20, out var rate) || !DecimalText.TryParse(cur.SubtotalAmount, 8, 20, out var sub)
                || !DecimalText.TryParse(cur.TaxAmount, 8, 20, out var tax) || !DecimalText.TryParse(cur.TotalAmount, 8, 20, out var tot))
                throw Invalid("amount", "Stored invoice amounts are invalid.");
            var lineBasis = cur.Lines.Select(l => new ApInvoiceLineBasis(
                l.Id,
                DecimalText.TryParse(l.Quantity, 8, 20, out var q) ? q : 0m,
                DecimalText.TryParse(l.NetAmount, 8, 20, out var n) ? n : 0m,
                DecimalText.TryParse(l.TaxAmount, 8, 20, out var v) ? v : 0m,
                l.ReceiptId)).ToArray();
            var plan = await accounting.PrepareApInvoiceAsync(cur.LedgerId, cur.InvoiceDate, cur.CurrencyCode, rate, sub, tax, lineBasis, ct).ConfigureAwait(false);
            var posted = await posting.PostAsync(new PostingRequest(
                cur.LedgerId, cur.InvoiceDate, new PostingSourceKey("ap.invoice", cur.Id, cur.Version, plan.PostingPurpose),
                $"AP Invoice {cur.SupplierInvoiceNo}", plan.PolicyVersion, plan.Lines), ct).ConfigureAwait(false);
            var next = cur with { State = "posted", JournalId = posted.JournalId, OpenAmount = cur.TotalAmount };
            await store.UpdateInvoiceAsync(next, tot, ct).ConfigureAwait(false);
            var saved = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ap.invoice.posted", "ap.invoice", id, "AP-01", $"Journal {posted.DocumentNumber}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ap.invoice", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<SupplierInvoiceDto> CancelInvoiceAsync(Guid id, long expectedVersion, string reason, CancellationToken cancellationToken)
    {
        var detail = Text(reason, "reason", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.InvoiceCancel, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
                return await store.GetInvoiceAsync(ReplayId(replay.ResourceId), ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            await store.LockInvoiceSourcesAsync(id, ct).ConfigureAwait(false);
            var invoice = await store.LockInvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            if (invoice.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (invoice.State is not ("draft" or "submitted" or "approved")) throw Invalid("state", "Only an unposted invoice can be cancelled.");
            await store.ClearInvoiceMatchesAsync(id, ct).ConfigureAwait(false);
            await store.UpdateInvoiceAsync(invoice with { State = "cancelled", MatchStatus = "exception_hold" }, 0m, ct).ConfigureAwait(false);
            var saved = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            await audit.WriteAsync(new AuditEntry("ap.invoice.cancelled", "ap.invoice", id, "AP-01", detail), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ap.invoice", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    public Task<SupplierInvoiceDto> SetHoldAsync(Guid id, long expectedVersion, bool hold, string reason, CancellationToken cancellationToken)
    {
        var r = Text(reason, "reason", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(hold ? ApPermissions.HoldApply : ApPermissions.HoldRelease, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            if (idempotency.Replay is { } replay)
                return await store.GetInvoiceAsync(ReplayId(replay.ResourceId), ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            await store.LockInvoiceSourcesAsync(id, ct).ConfigureAwait(false);
            var cur = await store.LockInvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (!hold && cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Invoice creator cannot release hold (AP-02)."));
            var open = DecimalText.TryParse(cur.OpenAmount, 8, 20, out var o) ? o : 0m;
            if (!hold && !cur.MatchReady) throw new ErpException(new ErpError("ap.invoice.match_required", ErrorKind.Conflict, "Release cannot override missing, held or stale source matches."));
            var next = cur with { IsHeld = hold, HoldReason = hold ? r : null };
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
            await store.LockInvoiceSourcesAsync(invoiceId, ct).ConfigureAwait(false);
            var inv = await store.LockInvoiceAsync(invoiceId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ap invoice"));
            if (prep.State != "posted" || prep.JournalId is null || inv.State != "posted" || inv.JournalId is null || inv.IsHeld || !inv.MatchReady
                || prep.PartyId != inv.PartyId || prep.LedgerId != inv.LedgerId || prep.CurrencyCode != inv.CurrencyCode)
                throw new ErpException(new ErpError("ap.prepayment.invalid_target", ErrorKind.Conflict, "Posted matching supplier/ledger/currency and current unheld invoice are required."));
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

    private IReadOnlyList<SupplierInvoiceLineDto> ValidateLines(IReadOnlyList<SupplierInvoiceLineInput>? inputs, decimal subtotal, decimal tax)
    {
        if (inputs is null) return []; // Legacy header-only invoice requires a fresh legacy match.
        if (inputs.Count is < 1 or > 100) throw Invalid("lines", "1..100 invoice lines required.");
        var lines = new List<SupplierInvoiceLineDto>();
        var netSum = 0m; var taxSum = 0m;
        foreach (var line in inputs)
        {
            if (line is null || !DecimalText.TryParse(line.Quantity, 8, 20, out var quantity) || quantity <= 0m
                || !DecimalText.TryParse(line.NetAmount, 8, 20, out var net) || net < 0m
                || !DecimalText.TryParse(line.TaxAmount, 8, 20, out var vat) || vat < 0m
                || line.PoId is null || line.PoId == Guid.Empty || line.PoLineId == Guid.Empty || line.ReceiptId == Guid.Empty
                || (line.PoId is null && (line.PoLineId is not null || line.ReceiptId is not null))) throw Invalid("lines", "Invalid invoice line or source.");
            lines.Add(new(ids.NewId(), lines.Count + 1, Text(line.Description, "description", 300), DecimalText.Format(quantity), DecimalText.Format(net), DecimalText.Format(vat), line.PoId, line.PoLineId, line.ReceiptId));
            netSum += net; taxSum += vat;
        }
        if (netSum != subtotal || taxSum != tax) throw Invalid("lines", "Line net and tax totals must equal the invoice header.");
        return lines;
    }
    private static Guid ReplayId(Guid? id) => id ?? throw new InvalidOperationException("Invoice replay resource is missing.");
    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ap.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ap.input.invalid", m));
}
