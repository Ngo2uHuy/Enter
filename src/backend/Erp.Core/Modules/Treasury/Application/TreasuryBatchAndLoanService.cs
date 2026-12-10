using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Treasury.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Treasury.Application;

[Capability("CAS-06")]
[Capability("CAS-11")]
public sealed class TreasuryBatchAndLoanService(ITransactionRunner transactions, ITreasuryStore store,
    IPermissionService permissions, IStepUpVerifier stepUp, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<PaymentBatchExportDto>> ListBatchExportsAsync(int limit, CancellationToken ct)
        => ReadAsync(TreasuryPermissions.PaymentExportBankFile, c => store.ListBatchExportsAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<PaymentBatchExportDto> ExportBankPaymentBatchAsync(Guid cashAccountId, string format, IReadOnlyList<Guid> paymentIds, string currency, Guid sessionId, CancellationToken cancellationToken)
    {
        if (cashAccountId == Guid.Empty || paymentIds is null || paymentIds.Count == 0) throw Invalid("paymentIds", "Required.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TreasuryPermissions.PaymentExportBankFile, ct).ConfigureAwait(false);
            await stepUp.RequireStepUpAsync(sessionId, "cas.payment.export_bank_file", ct).ConfigureAwait(false);
            decimal total = 0m;
            foreach (var pid in paymentIds)
            {
                var p = await store.GetPaymentAsync(pid, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("payment"));
                if (p.State != "approved") throw new ErpException(new ErpError("cas.batch.unapproved_payment", ErrorKind.Conflict, "Only approved payments can enter export batch."));
                total += DecimalText.TryParse(p.Amount, 8, 20, out var a) ? a : 0m;
            }
            var cur = currency.Trim().ToUpperInvariant();
            var fmt = format.Trim().ToUpperInvariant();
            var hash = TreasuryMath.ComputeBatchManifestHash(cashAccountId, fmt, paymentIds, total, cur);
            var dto = new PaymentBatchExportDto(ids.NewId(), cashAccountId, fmt, paymentIds, DecimalText.Format(total), cur, hash, 1, "exported_unpaid", scopes.Current.RequiredUser.Value, 1);
            await store.InsertBatchExportAsync(dto, total, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("cas.batch.exported", "cas.batch", dto.Id, "CAS-06", $"SHA256 {hash[..12]}", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cas.batch", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<BankLoanDto>> ListLoansAsync(int limit, CancellationToken ct)
        => ReadAsync(TreasuryPermissions.LoanView, c => store.ListLoansAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<BankLoanDto> CreateLoanAsync(Guid ledgerId, string contractNo, string lender, string principalText, string rateText, int basis, string currency, DateOnly start, DateOnly maturity, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || maturity <= start || basis is not (360 or 365)) throw Invalid("maturityDate", "Invalid.");
        if (!DecimalText.TryParse(principalText, 8, 20, out var prin) || prin <= 0m || !DecimalText.TryParse(rateText, 6, 10, out var rate) || rate < 0m) throw Invalid("principalAmount", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TreasuryPermissions.LoanCreate, ct).ConfigureAwait(false);
            var dto = new BankLoanDto(ids.NewId(), ledgerId, Text(contractNo, "contractNo", 64), Text(lender, "lenderName", 200), DecimalText.Format(prin), DecimalText.Format(prin), DecimalText.Format(rate), basis, currency.Trim().ToUpperInvariant(), start, maturity, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertLoanAsync(dto, prin, rate, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("cas.loan.created", "cas.loan", dto.Id, "CAS-11", dto.ContractNo), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cas.loan", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("cas.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "cas.input.invalid", m));
}
