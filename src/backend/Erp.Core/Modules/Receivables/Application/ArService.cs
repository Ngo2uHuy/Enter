using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Receivables.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Receivables.Application;

[Capability("AR-01")]
[Capability("AR-02")]
[Capability("AR-03")]
[Capability("AR-04")]
public sealed class ArService(ITransactionRunner transactions, IArStore store, IPostingService posting,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<CustomerInvoiceDto>> ListInvoicesAsync(Guid? partyId, int limit, CancellationToken ct)
        => ReadAsync(ArPermissions.InvoiceView, c => store.ListInvoicesAsync(partyId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<CustomerInvoiceDto> CreateInvoiceAsync(Guid ledgerId, Guid partyId, DateOnly invDate, DateOnly dueDate, string currency, string rateText, string subText, string taxText, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || partyId == Guid.Empty || dueDate < invDate) throw Invalid("dueDate", "Invalid header.");
        if (!DecimalText.TryParse(rateText, 12, 20, out var rate) || rate <= 0m || !DecimalText.TryParse(subText, 8, 20, out var sub) || sub < 0m || !DecimalText.TryParse(taxText, 8, 20, out var tax) || tax < 0m) throw Invalid("amount", "Invalid decimals.");
        var tot = sub + tax;
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ArPermissions.InvoiceCreate, ct).ConfigureAwait(false);
            var dto = new CustomerInvoiceDto(ids.NewId(), ledgerId, partyId, null, invDate, dueDate, currency.Trim().ToUpperInvariant(), DecimalText.Format(rate), DecimalText.Format(sub), DecimalText.Format(tax), DecimalText.Format(tot), DecimalText.Format(tot), "draft", null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertInvoiceAsync(dto, sub, tax, tot, rate, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ar.invoice.created", "ar.invoice", dto.Id, "AR-01", "Create AR invoice", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ar.invoice", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<CustomerInvoiceDto> PostInvoiceAsync(Guid id, long expectedVersion, IReadOnlyList<PostingLine>? lines, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ArPermissions.InvoicePost, ct).ConfigureAwait(false);
            var cur = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ar invoice"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State == "posted") return cur;
            Guid? jid = null;
            string? docNo = cur.InvoiceNumber;
            if (lines is { Count: >= 2 })
            {
                await posting.LockPeriodAsync(cur.LedgerId, cur.InvoiceDate, ct).ConfigureAwait(false);
                var res = await posting.PostAsync(new PostingRequest(cur.LedgerId, cur.InvoiceDate, new PostingSourceKey("ar.invoice", cur.Id, cur.Version, "post"), $"AR Invoice {cur.Id:N}", "ar-v1", lines), ct).ConfigureAwait(false);
                jid = res.JournalId; docNo = res.DocumentNumber;
            }
            var open = DecimalText.TryParse(cur.OpenAmount, 8, 20, out var o) ? o : 0m;
            var next = cur with { State = "posted", JournalId = jid, InvoiceNumber = docNo ?? $"AR-{cur.Id:N}"[..12] };
            await store.UpdateInvoiceAsync(next, open, ct).ConfigureAwait(false);
            var saved = await store.GetInvoiceAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ar.invoice.posted", "ar.invoice", id, "AR-01", "Posted AR invoice"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ar.invoice", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<CustomerReceiptDto>> ListReceiptsAsync(Guid? partyId, int limit, CancellationToken ct)
        => ReadAsync(ArPermissions.ReceiptView, c => store.ListReceiptsAsync(partyId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<CustomerReceiptDto> CreateReceiptAsync(Guid ledgerId, Guid partyId, DateOnly date, string currency, string rateText, string amountText, string discountText, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || partyId == Guid.Empty) throw Invalid("partyId", "Required.");
        if (!DecimalText.TryParse(rateText, 12, 20, out var rate) || rate <= 0m || !DecimalText.TryParse(amountText, 8, 20, out var amt) || amt <= 0m || !DecimalText.TryParse(discountText, 8, 20, out var disc) || disc < 0m) throw Invalid("amount", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ArPermissions.ReceiptCreate, ct).ConfigureAwait(false);
            var dto = new CustomerReceiptDto(ids.NewId(), ledgerId, partyId, null, date, currency.Trim().ToUpperInvariant(), DecimalText.Format(rate), DecimalText.Format(amt), DecimalText.Format(amt), DecimalText.Format(disc), "posted", null, scopes.Current.RequiredUser.Value, 1);
            await store.InsertReceiptAsync(dto, amt, rate, disc, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ar.receipt.created", "ar.receipt", dto.Id, "AR-02", "AR receipt"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ar.receipt", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<ReceiptAllocationDto> AllocateReceiptAsync(Guid receiptId, Guid invoiceId, DateOnly allocDate, string amountText, string discountText, CancellationToken cancellationToken)
    {
        if (!DecimalText.TryParse(amountText, 8, 20, out var amt) || amt <= 0m || !DecimalText.TryParse(discountText, 8, 20, out var disc) || disc < 0m) throw Invalid("amount", "> 0.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ArPermissions.ReceiptAllocate, ct).ConfigureAwait(false);
            var rcpt = await store.GetReceiptAsync(receiptId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ar receipt"));
            var inv = await store.GetInvoiceAsync(invoiceId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ar invoice"));
            var unapplied = DecimalText.TryParse(rcpt.UnappliedAmount, 8, 20, out var u) ? u : 0m;
            var open = DecimalText.TryParse(inv.OpenAmount, 8, 20, out var o) ? o : 0m;
            if (amt > unapplied) throw new ErpException(new ErpError("ar.alloc.exceeds_unapplied", ErrorKind.Conflict, "Exceeds unapplied cash."));
            if (amt + disc > open) throw new ErpException(new ErpError("ar.alloc.exceeds_open", ErrorKind.Conflict, "Exceeds open amount."));
            var alloc = new ReceiptAllocationDto(ids.NewId(), receiptId, invoiceId, allocDate, DecimalText.Format(amt), DecimalText.Format(disc), "active", 1);
            await store.InsertAllocationAsync(alloc, amt, disc, ct).ConfigureAwait(false);
            await store.UpdateReceiptAsync(rcpt, unapplied - amt, ct).ConfigureAwait(false);
            await store.UpdateInvoiceAsync(inv, open - amt - disc, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ar.receipt.allocated", "ar.receipt", receiptId, "AR-02", $"Alloc {DecimalText.Format(amt)}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ar.allocation", alloc.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return alloc;
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ar.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ar.input.invalid", m));
}
