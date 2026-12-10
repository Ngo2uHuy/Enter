using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Receivables.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Receivables.Application;

[Capability("AR-03")]
[Capability("AR-04")]
public sealed class ArNotesAndAgingService(ITransactionRunner transactions, IArStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<CustomerNoteDto>> ListNotesAsync(Guid? invoiceId, int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(ArPermissions.NoteView, c).ConfigureAwait(false); return await store.ListNotesAsync(invoiceId, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<CustomerNoteDto> CreateNoteAsync(Guid origInvId, string kind, DateOnly date, string amountText, string taxText, string reason, CancellationToken cancellationToken)
    {
        if (kind is not ("credit_note" or "debit_note") || string.IsNullOrWhiteSpace(reason)) throw Invalid("reason", "Invalid.");
        if (!DecimalText.TryParse(amountText, 8, 20, out var amt) || amt <= 0m || !DecimalText.TryParse(taxText, 8, 20, out var tax) || tax < 0m) throw Invalid("amount", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ArPermissions.NoteCreate, ct).ConfigureAwait(false);
            var orig = await store.GetInvoiceAsync(origInvId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("original ar invoice"));
            var origTot = DecimalText.TryParse(orig.TotalAmount, 8, 20, out var t) ? t : 0m;
            if (kind == "credit_note" && amt + tax > origTot) throw new ErpException(new ErpError("ar.note.exceeds_original", ErrorKind.Conflict, "Credit note exceeds original invoice."));
            var dto = new CustomerNoteDto(ids.NewId(), orig.LedgerId, origInvId, kind, date, DecimalText.Format(amt), DecimalText.Format(tax), reason.Trim(), "draft", null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertNoteAsync(dto, amt, tax, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ar.note.created", "ar.note", dto.Id, "AR-03", kind), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ar.note", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<AgingBucketDto> GetAgingAsOfAsync(Guid partyId, DateOnly asOf, CancellationToken ct)
        => transactions.ReadAsync(async c =>
        {
            RequireCompany();
            await permissions.RequireAsync(ArPermissions.AgingView, c).ConfigureAwait(false);
            var invs = (await store.ListInvoicesAsync(partyId, 100, c).ConfigureAwait(false)).Where(i => i.State == "posted").Select(i => (i.Id, i.InvoiceDate, i.DueDate, DecimalText.TryParse(i.TotalAmount, 8, 20, out var t) ? t : 0m)).ToList();
            var allocs = (await store.ListAllocationsForPartyAsync(partyId, c).ConfigureAwait(false)).Where(a => a.Status == "active").Select(a => (a.InvoiceId, a.AllocationDate, (DecimalText.TryParse(a.AllocatedAmount, 8, 20, out var x) ? x : 0m) + (DecimalText.TryParse(a.DiscountAmount, 8, 20, out var d) ? d : 0m))).ToList();
            return ArAgingMath.ComputeAsOf(partyId, asOf, invs, allocs);
        }, ct);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ar.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ar.input.invalid", m));
}
