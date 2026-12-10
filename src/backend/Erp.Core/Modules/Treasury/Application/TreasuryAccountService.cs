using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Treasury.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Treasury.Application;

[Capability("CAS-01")]
[Capability("CAS-03")]
public sealed class TreasuryAccountService(ITransactionRunner transactions, ITreasuryStore store,
    IPermissionService permissions, IFieldMaskingService masking, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<CashAccountDto>> ListAccountsAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c =>
        {
            RequireCompany();
            await permissions.RequireAsync(TreasuryPermissions.AccountView, c).ConfigureAwait(false);
            var items = await store.ListAccountsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false);
            var canUnmask = await permissions.HasAsync(TreasuryPermissions.SignerConfigure, c).ConfigureAwait(false);
            return canUnmask ? items : items.Select(a => a with { AccountNumber = masking.Mask(a.AccountNumber, "last4") }).ToList();
        }, ct);

    public Task<CashAccountDto> CreateAccountAsync(string code, string name, string kind, string? bankName, string? accountNumber, string currency, Guid glAccountId, Guid? signerId, CancellationToken cancellationToken)
    {
        if (kind is not ("cash" or "bank") || glAccountId == Guid.Empty) throw Invalid("accountKind", "Invalid.");
        var c = Text(code, "code", 32).ToUpperInvariant(); var n = Text(name, "name", 200);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TreasuryPermissions.AccountCreate, ct).ConfigureAwait(false);
            var dto = new CashAccountDto(ids.NewId(), c, n, kind, bankName?.Trim(), accountNumber?.Trim(), currency.Trim().ToUpperInvariant(), glAccountId, signerId, "pending_approval", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertAccountAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("cas.account.created", "cas.account", dto.Id, "CAS-01", c), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cas.account", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto with { AccountNumber = masking.Mask(dto.AccountNumber, "last4") };
        }, cancellationToken);
    }

    public Task<IReadOnlyList<CashTransferDto>> ListTransfersAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(TreasuryPermissions.TransferView, c).ConfigureAwait(false); return await store.ListTransfersAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("cas.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "cas.input.invalid", m));
}
