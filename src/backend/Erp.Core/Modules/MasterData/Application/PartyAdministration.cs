using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Reference;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.MasterData.Application;

[Capability("MDM-01")]
[Capability("MDM-08")]
public sealed class PartyAdministration(ITransactionRunner transactions, IPartyStore store, ICurrencyCatalog currencies,
    IPermissionService permissions, IFieldMaskingService masking, IExecutionScopeAccessor scopes, IClock clock,
    IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<PartyDto>> ListAsync(string? afterCode, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return transactions.ReadAsync(async c =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(MasterDataPermissions.PartyView, c).ConfigureAwait(false);
            var list = await store.ListPartiesAsync(afterCode, limit, c).ConfigureAwait(false);
            var masked = new List<PartyDto>(list.Count);
            foreach (var p in list) masked.Add(await MaskPartyAsync(p, c).ConfigureAwait(false));
            return (IReadOnlyList<PartyDto>)masked;
        }, ct);
    }

    public Task<PartyDto> SaveAsync(SavePartyCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var code = ValidateCode(cmd.Code);
        var name = ValidateText(cmd.LegalName, "legalName", 200);
        if (cmd.PartyKind is not ("organization" or "individual")) throw Invalid("partyKind", "organization|individual.");
        if (!cmd.IsCustomer && !cmd.IsSupplier) throw Invalid("isCustomer", "Must be customer or supplier.");
        if (cmd.Status is not ("active" or "inactive")) throw Invalid("status", "active|inactive.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(cmd.Id is null ? MasterDataPermissions.PartyCreate : MasterDataPermissions.PartyEdit, ct).ConfigureAwait(false);
            if (cmd.Id is { } id)
            {
                var cur = await store.GetPartyAsync(id, ct).ConfigureAwait(false) ?? throw Missing("party");
                if (cur.Status == "merged") throw new ErpException(new ErpError("mdm.party.merged", ErrorKind.Conflict, "Party merged."));
                if (cmd.Version is null) throw new ErpException(PlatformErrors.VersionRequired());
                if (cur.Version != cmd.Version.Value) throw new ErpException(PlatformErrors.VersionMismatch());
                var next = cur with { Code = code, LegalName = name, PartyKind = cmd.PartyKind, IsCustomer = cmd.IsCustomer, IsSupplier = cmd.IsSupplier, TaxId = Clean(cmd.TaxId), NationalId = Clean(cmd.NationalId), AddressLine = Clean(cmd.AddressLine), AdminUnitCode = Clean(cmd.AdminUnitCode), Status = cmd.Status };
                await store.UpdatePartyAsync(next, ct).ConfigureAwait(false);
                var saved = await store.GetPartyAsync(id, ct).ConfigureAwait(false) ?? next;
                await audit.WriteAsync(new AuditEntry("mdm.party.updated", "mdm.party", saved.Id, "MDM-01", "Update party", After: JsonSerializer.SerializeToElement(new { saved.Code, saved.LegalName, saved.Status })), ct).ConfigureAwait(false);
                await idempotency.CompleteAsync(new(200, "mdm.party", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
                return await MaskPartyAsync(saved, ct).ConfigureAwait(false);
            }
            var created = new PartyDto(ids.NewId(), code, name, cmd.PartyKind, cmd.IsCustomer, cmd.IsSupplier, Clean(cmd.TaxId), Clean(cmd.NationalId), Clean(cmd.AddressLine), Clean(cmd.AdminUnitCode), cmd.Status, null, 1);
            await store.InsertPartyAsync(created, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mdm.party.created", "mdm.party", created.Id, "MDM-01", "Create party", After: JsonSerializer.SerializeToElement(new { created.Id, created.Code, created.IsCustomer, created.IsSupplier })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mdm.party", created.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return await MaskPartyAsync(created, ct).ConfigureAwait(false);
        }, cancellationToken);
    }

    public Task<IReadOnlyList<PartyBankAccountDto>> ListBankAccountsAsync(Guid partyId, CancellationToken ct)
        => transactions.ReadAsync(async c =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(MasterDataPermissions.PartyView, c).ConfigureAwait(false);
            var canUnmask = await permissions.HasAsync(MasterDataPermissions.PartyBankView, c).ConfigureAwait(false);
            var rows = await store.ListBankAccountsAsync(partyId, c).ConfigureAwait(false);
            return (IReadOnlyList<PartyBankAccountDto>)rows.Select(b => canUnmask ? b : b with { AccountNumber = masking.Mask(b.AccountNumber, "last4") ?? "••••" }).ToList();
        }, ct);

    public Task<PartyBankAccountDto> ProposeBankAccountAsync(ProposePartyBankCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var bankName = ValidateText(cmd.BankName, "bankName", 200);
        var accNum = ValidateText(cmd.AccountNumber, "accountNumber", 64);
        var holder = ValidateText(cmd.AccountHolder, "accountHolder", 200);
        var cur = cmd.CurrencyCode.Trim().ToUpperInvariant();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(MasterDataPermissions.PartyBankEdit, ct).ConfigureAwait(false);
            if (await currencies.FindAsync(cur, ct).ConfigureAwait(false) is null) throw Invalid("currencyCode", "Invalid currency.");
            _ = await store.GetPartyAsync(cmd.PartyId, ct).ConfigureAwait(false) ?? throw Missing("party");
            var bank = new PartyBankAccountDto(ids.NewId(), cmd.PartyId, bankName, Clean(cmd.BankCode), accNum, holder, cur, "pending_approval", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertBankAccountAsync(bank, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mdm.party.bank_proposed", "mdm.party_bank", bank.Id, "MDM-01", "Propose bank", After: JsonSerializer.SerializeToElement(new { bank.Id, bank.PartyId, masked = masking.Mask(accNum, "last4") })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mdm.party_bank", bank.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return bank with { AccountNumber = masking.Mask(bank.AccountNumber, "last4") ?? "••••" };
        }, cancellationToken);
    }

    public Task<PartyBankAccountDto> ApproveBankAccountAsync(Guid bankId, long version, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(MasterDataPermissions.PartyBankEdit, ct).ConfigureAwait(false);
            var cur = await store.GetBankAccountAsync(bankId, ct).ConfigureAwait(false) ?? throw Missing("party bank");
            if (cur.Version != version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "pending_approval") throw new ErpException(new ErpError("mdm.party_bank.conflict", ErrorKind.Conflict, "Not pending."));
            if (cur.ProposedBy == scopes.Current.RequiredUser.Value) throw new ErpException(new ErpError("mdm.party_bank.independent_required", ErrorKind.Forbidden, "Independent approver required (SOD-01)."));
            await store.ApproveBankAccountAsync(cur, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            var updated = await store.GetBankAccountAsync(bankId, ct).ConfigureAwait(false) ?? cur with { Status = "active", ApprovedBy = scopes.Current.RequiredUser.Value, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("mdm.party.bank_approved", "mdm.party_bank", updated.Id, "MDM-01", "Approve bank", After: JsonSerializer.SerializeToElement(new { updated.Id, updated.Status })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "mdm.party_bank", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated with { AccountNumber = masking.Mask(updated.AccountNumber, "last4") ?? "••••" };
        }, cancellationToken);

    public Task<PartyMergeDto> MergeAsync(MergePartyCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var reason = ValidateText(cmd.Reason, "reason", 500);
        if (cmd.SourcePartyId == cmd.TargetPartyId) throw Invalid("targetPartyId", "Source != Target.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(MasterDataPermissions.PartyMerge, ct).ConfigureAwait(false);
            var src = await store.GetPartyAsync(cmd.SourcePartyId, ct).ConfigureAwait(false) ?? throw Missing("source party");
            var tgt = await store.GetPartyAsync(cmd.TargetPartyId, ct).ConfigureAwait(false) ?? throw Missing("target party");
            if (src.Version != cmd.SourceVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (src.Status == "merged" || tgt.Status != "active") throw new ErpException(new ErpError("mdm.party.merge_conflict", ErrorKind.Conflict, "Invalid party state for merge."));
            var log = new PartyMergeDto(ids.NewId(), src.Id, tgt.Id, scopes.Current.RequiredUser.Value, reason, clock.UtcNow);
            await store.MergePartyAsync(src, tgt, log, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mdm.party.merged", "mdm.party", src.Id, "MDM-08", reason, After: JsonSerializer.SerializeToElement(log)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "mdm.party_merge", log.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return log;
        }, cancellationToken);
    }

    private async Task<PartyDto> MaskPartyAsync(PartyDto p, CancellationToken ct) => p with { NationalId = await masking.ApplyAsync("person.national_id", p.NationalId, ct).ConfigureAwait(false) };
    private void RequireTenantScope() { if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null) throw new ErpException(PlatformErrors.Forbidden("mdm.tenant_scope")); _ = scopes.Current.RequiredTenant; }
    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
    private static string ValidateCode(string? v) { var s = v?.Trim().ToUpperInvariant() ?? ""; if (s.Length is < 2 or > 50 || !s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')) throw Invalid("code", "2..50 ASCII."); return s; }
    private static string ValidateText(string? v, string f, int max) { if (string.IsNullOrWhiteSpace(v) || v.Trim().Length > max) throw Invalid(f, $"Max {max}."); return v.Trim(); }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "mdm.input.invalid", m));
    private static ErpException Missing(string t) => new(PlatformErrors.NotFound(t));
}
