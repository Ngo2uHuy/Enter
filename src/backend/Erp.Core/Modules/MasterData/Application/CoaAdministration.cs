using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.MasterData.Application;

[Capability("MDM-06")]
public sealed class CoaAdministration(ITransactionRunner transactions, IRatesTermsCoaStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<CoaAccountDto>> ListAccountsAsync(string? afterCode, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return ReadAsync(MasterDataPermissions.CoaView, c => store.ListAccountsAsync(afterCode, limit, c), ct);
    }

    public Task<CoaAccountDto> SaveAccountAsync(SaveCoaAccountCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var code = cmd.Code?.Trim().ToUpperInvariant() ?? "";
        if (code.Length is < 2 or > 32 || !code.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.')) throw Invalid("code", "2..32 ASCII.");
        var name = ValidateText(cmd.Name, "name", 200);
        if (cmd.AccountType is not ("asset" or "liability" or "equity" or "revenue" or "expense" or "off_balance")) throw Invalid("accountType", "Invalid.");
        if (cmd.NormalSide is not ("debit" or "credit")) throw Invalid("normalSide", "debit|credit.");
        if (cmd.Status is not ("active" or "inactive")) throw Invalid("status", "active|inactive.");
        if (cmd.EffectiveTo is { } end && end < cmd.EffectiveFrom) throw Invalid("effectiveTo", "effectiveTo < effectiveFrom.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            var perm = cmd.Id is null ? MasterDataPermissions.CoaCreate : (cmd.Status == "inactive" ? MasterDataPermissions.CoaDeactivate : MasterDataPermissions.CoaEdit);
            await permissions.RequireAsync(perm, ct).ConfigureAwait(false);
            if (cmd.ParentId is { } pid && await store.GetAccountAsync(pid, ct).ConfigureAwait(false) is null) throw Missing("parent account");
            if (cmd.Id is { } id)
            {
                var cur = await store.GetAccountAsync(id, ct).ConfigureAwait(false) ?? throw Missing("account");
                if (cmd.Version is null) throw new ErpException(PlatformErrors.VersionRequired());
                if (cur.Version != cmd.Version.Value) throw new ErpException(PlatformErrors.VersionMismatch());
                if (cur.UsedInJournals && (cmd.Status == "inactive" || cmd.AccountType != cur.AccountType || cmd.NormalSide != cur.NormalSide))
                    throw new ErpException(new ErpError("mdm.coa.account_in_use", ErrorKind.Conflict, "Account already used in journals."));
                var next = cur with { Code = code, Name = name, AccountType = cmd.AccountType, NormalSide = cmd.NormalSide, Postable = cmd.Postable, Status = cmd.Status, EffectiveFrom = cmd.EffectiveFrom, EffectiveTo = cmd.EffectiveTo, ParentId = cmd.ParentId };
                await store.UpdateAccountAsync(next, ct).ConfigureAwait(false);
                var saved = await store.GetAccountAsync(id, ct).ConfigureAwait(false) ?? next;
                await audit.WriteAsync(new AuditEntry("mdm.coa.updated", "mdm.coa", saved.Id, "MDM-06", "Update CoA", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
                await idempotency.CompleteAsync(new(200, "mdm.coa", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
                return saved;
            }
            var created = new CoaAccountDto(ids.NewId(), code, name, cmd.AccountType, cmd.NormalSide, cmd.Postable, cmd.Status, cmd.EffectiveFrom, cmd.EffectiveTo, cmd.ParentId, false, 1);
            await store.InsertAccountAsync(created, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mdm.coa.created", "mdm.coa", created.Id, "MDM-06", "Create CoA", After: JsonSerializer.SerializeToElement(created)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mdm.coa", created.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return created;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<AccountRoleBindingDto>> ListRoleBindingsAsync(string? regimeId, int? fiscalYear, CancellationToken ct)
        => ReadAsync(MasterDataPermissions.CoaView, c => store.ListRoleBindingsAsync(regimeId, fiscalYear, c), ct);

    public Task<AccountRoleBindingDto> SaveRoleBindingAsync(SaveAccountRoleBindingCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.RegimeId is not ("TT99" or "TT133" or "TT58")) throw Invalid("regimeId", "TT99|TT133|TT58.");
        if (cmd.FiscalYear is < 2000 or > 2100) throw Invalid("fiscalYear", "2000..2100.");
        var role = ValidateText(cmd.AccountRole, "accountRole", 80);
        if (cmd.BindingStatus is not ("draft" or "verified" or "active")) throw Invalid("bindingStatus", "draft|verified|active.");
        if (cmd.RegimeId == "TT58" && cmd.BindingStatus == "active")
            throw new ErpException(new ErpError("LEGAL_BINDING_NOT_APPROVED", ErrorKind.Conflict, "TT58 numeric statutory binding is legal_binding_pending."));
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(MasterDataPermissions.CoaEdit, ct).ConfigureAwait(false);
            var acc = await store.GetAccountAsync(cmd.AccountId, ct).ConfigureAwait(false) ?? throw Missing("account");
            if (!acc.Postable || acc.Status != "active") throw Invalid("accountId", "Must bind to active postable account.");
            var binding = new AccountRoleBindingDto(ids.NewId(), cmd.RegimeId, cmd.FiscalYear, role, acc.Id, acc.Code, cmd.RequiredDimensions ?? [], cmd.BindingStatus, 1);
            await store.UpsertRoleBindingAsync(binding, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mdm.coa.role_bound", "mdm.coa", acc.Id, "MDM-06", $"Bind {cmd.RegimeId}/{cmd.FiscalYear}/{role}", After: JsonSerializer.SerializeToElement(binding)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "mdm.coa_binding", binding.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return binding;
        }, cancellationToken);
    }

    private void RequireCompanyScope() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("mdm.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompanyScope(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string ValidateText(string? v, string f, int max) { if (string.IsNullOrWhiteSpace(v) || v.Trim().Length > max) throw Invalid(f, $"Max {max}."); return v.Trim(); }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "mdm.input.invalid", m));
    private static ErpException Missing(string t) => new(PlatformErrors.NotFound(t));
}
