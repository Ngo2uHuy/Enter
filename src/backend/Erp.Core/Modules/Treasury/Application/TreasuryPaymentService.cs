using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Treasury.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Treasury.Application;

[Capability("CAS-02")]
public sealed class TreasuryPaymentService(ITransactionRunner transactions, ITreasuryStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<CashPaymentDto>> ListPaymentsAsync(string? state, int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(TreasuryPermissions.PaymentView, c).ConfigureAwait(false); return await store.ListPaymentsAsync(state, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<CashPaymentDto> CreatePaymentAsync(Guid ledgerId, Guid cashAccountId, string direction, DateOnly payDate, Guid? partyId, Guid? apInvoiceId, string currency, string amountText, string beneficiary, string purpose, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || cashAccountId == Guid.Empty || direction is not ("receipt" or "payment")) throw Invalid("direction", "Invalid.");
        if (!DecimalText.TryParse(amountText, 8, 20, out var amt) || amt <= 0m) throw Invalid("amount", "> 0.");
        var ben = Text(beneficiary, "beneficiarySnapshot", 250); var purp = Text(purpose, "purpose", 300);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(direction == "receipt" ? TreasuryPermissions.ReceiptCreate : TreasuryPermissions.PaymentCreate, ct).ConfigureAwait(false);
            if (apInvoiceId is { } apId && await store.IsApInvoiceHeldAsync(apId, ct).ConfigureAwait(false))
                throw new ErpException(new ErpError("ap.invoice.held", ErrorKind.Conflict, "Held AP invoice cannot enter payment run."));
            var dto = new CashPaymentDto(ids.NewId(), ledgerId, cashAccountId, direction, payDate, partyId, apInvoiceId, currency.Trim().ToUpperInvariant(), DecimalText.Format(amt), ben, purp, "draft", null, scopes.Current.RequiredUser.Value, null, null, 1);
            await store.InsertPaymentAsync(dto, amt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("cas.payment.created", "cas.payment", dto.Id, "CAS-02", purp), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cas.payment", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<CashPaymentDto> ApprovePaymentAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => TransitionAsync(id, expectedVersion, TreasuryPermissions.PaymentApprove, "draft", "approved", true, cancellationToken);

    public Task<CashPaymentDto> ReleasePaymentAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => TransitionAsync(id, expectedVersion, TreasuryPermissions.PaymentRelease, "approved", "released", false, cancellationToken);

    private Task<CashPaymentDto> TransitionAsync(Guid id, long ver, PermissionKey perm, string needState, string nextState, bool isApprove, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(perm, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPaymentAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("payment"));
            if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State != needState) throw new ErpException(new ErpError("cas.payment.invalid_state", ErrorKind.Conflict, $"Must be {needState}."));
            if (isApprove && cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Creator cannot approve."));
            if (!isApprove && cur.ApprovedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Approver cannot release (SOD-04)."));
            var next = isApprove ? cur with { State = nextState, ApprovedBy = actor } : cur with { State = nextState, ReleasedBy = actor };
            await store.UpdatePaymentAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetPaymentAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry($"cas.payment.{nextState}", "cas.payment", id, "CAS-02", nextState), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "cas.payment", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("cas.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "cas.input.invalid", m));
}
