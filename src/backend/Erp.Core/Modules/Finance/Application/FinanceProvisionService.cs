using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application;

[Capability("FIN-21")]
public sealed class FinanceProvisionService(ITransactionRunner transactions, IFinanceExtendedStore store, IPostingService posting,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<ProvisionEntryDto>> ListAsync(Guid? ledgerId, int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(FinancePermissions.ProvisionView, c).ConfigureAwait(false); return await store.ListProvisionsAsync(ledgerId, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<ProvisionEntryDto> CalculateAsync(Guid ledgerId, Guid periodId, string kind, string basisSummary, string amountText, string currency, string policyVersion, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || periodId == Guid.Empty) throw Invalid("ledgerId", "Required.");
        if (kind is not ("ar_bad_debt" or "inventory_writedown" or "investment_impairment")) throw Invalid("provisionKind", "Invalid.");
        if (!DecimalText.TryParse(amountText, 8, 20, out var amt) || amt <= 0m) throw Invalid("amount", "> 0.");
        var basis = Text(basisSummary, "basisSummary", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.ProvisionCalculate, ct).ConfigureAwait(false);
            var dto = new ProvisionEntryDto(ids.NewId(), ledgerId, periodId, kind, basis, DecimalText.Format(amt), currency.Trim().ToUpperInvariant(), Text(policyVersion, "policyVersion", 64), "calculated", null, scopes.Current.RequiredUser.Value, null, null, 1);
            await store.InsertProvisionAsync(dto, amt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.provision.calculated", "fin.provision", dto.Id, "FIN-21", kind, After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.provision", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<ProvisionEntryDto> ApproveAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.ProvisionApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetProvisionAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("provision"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "calculated") throw new ErpException(new ErpError("fin.provision.invalid_state", ErrorKind.Conflict, "Not calculated."));
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            await store.UpdateProvisionAsync(cur, "approved", actor, null, null, ct).ConfigureAwait(false);
            var saved = await store.GetProvisionAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "approved", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.provision.approved", "fin.provision", id, "FIN-21", "Approved"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.provision", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<ProvisionEntryDto> PostAsync(Guid id, long expectedVersion, DateOnly postingDate, IReadOnlyList<PostingLine> lines, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.ProvisionPost, ct).ConfigureAwait(false);
            var cur = await store.GetProvisionAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("provision"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "approved") throw new ErpException(new ErpError("fin.provision.not_approved", ErrorKind.Conflict, "Must be approved."));
            await posting.LockPeriodAsync(cur.LedgerId, postingDate, ct).ConfigureAwait(false);
            var res = await posting.PostAsync(new PostingRequest(cur.LedgerId, postingDate, new PostingSourceKey("fin.provision", cur.Id, cur.Version, cur.ProvisionKind), $"Provision {cur.ProvisionKind}", cur.PolicyVersion, lines), ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            await store.UpdateProvisionAsync(cur, "posted", cur.ApprovedBy, actor, res.JournalId, ct).ConfigureAwait(false);
            var saved = await store.GetProvisionAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "posted", PostedBy = actor, JournalId = res.JournalId, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.provision.posted", "fin.provision", id, "FIN-21", $"Journal {res.DocumentNumber}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.provision", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("fin.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "fin.input.invalid", m));
}
