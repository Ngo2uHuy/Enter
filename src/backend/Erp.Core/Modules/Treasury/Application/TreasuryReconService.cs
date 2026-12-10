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

[Capability("CAS-04")]
[Capability("CAS-05")]
public sealed class TreasuryReconService(ITransactionRunner transactions, ITreasuryStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<BankStatementLineDto>> ListStatementsAsync(Guid? cashAccountId, int limit, CancellationToken ct)
        => ReadAsync(TreasuryPermissions.StatementView, c => store.ListStatementLinesAsync(cashAccountId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<BankStatementLineDto> ImportStatementLineAsync(Guid cashAccountId, DateOnly date, string bankRef, string description, string amountText, string currency, CancellationToken cancellationToken)
    {
        if (cashAccountId == Guid.Empty) throw Invalid("cashAccountId", "Required.");
        if (!DecimalText.TryParse(amountText, 8, 20, out var amt)) throw Invalid("amount", "Invalid.");
        var r = Text(bankRef, "bankRef", 120); var d = Text(description, "description", 300); var cur = currency.Trim().ToUpperInvariant();
        var hash = TreasuryMath.ComputeStatementLineHash(cashAccountId, date, r, amt, cur);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TreasuryPermissions.StatementImport, ct).ConfigureAwait(false);
            var dto = new BankStatementLineDto(ids.NewId(), cashAccountId, date, r, d, DecimalText.Format(amt), cur, hash, null, false, 1);
            await store.InsertStatementLineAsync(dto, amt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("cas.statement.imported", "cas.statement", dto.Id, "CAS-04", r), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cas.statement", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<BankStatementLineDto> MatchStatementLineAsync(Guid lineId, long expectedVersion, Guid paymentId, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TreasuryPermissions.ReconMatch, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var line = await store.GetStatementLineAsync(lineId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("statement line"));
            if (line.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (line.Reconciled) throw new ErpException(new ErpError("cas.recon.already_matched", ErrorKind.Conflict, "Already reconciled."));
            var pay = await store.GetPaymentAsync(paymentId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("payment"));
            if (pay.ReleasedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Payment releaser cannot reconcile (SOD-06/D5)."));
            await store.UpdateStatementLineAsync(line with { MatchedPaymentId = paymentId, Reconciled = true }, actor, ct).ConfigureAwait(false);
            var saved = await store.GetStatementLineAsync(lineId, ct).ConfigureAwait(false) ?? line with { MatchedPaymentId = paymentId, Reconciled = true, Version = line.Version + 1 };
            await audit.WriteAsync(new AuditEntry("cas.recon.matched", "cas.recon", lineId, "CAS-05", $"Matched {paymentId:D}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "cas.recon", lineId, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("cas.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "cas.input.invalid", m));
}
