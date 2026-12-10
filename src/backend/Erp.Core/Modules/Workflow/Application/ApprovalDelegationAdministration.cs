using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Workflow.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Reference;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Workflow.Application;

[Capability("WFL-04")]
public sealed class ApprovalDelegationAdministration(ITransactionRunner transactions, IWorkflowStore store, ICurrencyCatalog currencies,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<ApprovalDelegationDto>> ListAsync(Guid? delegateUserId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "1..100.");
        return transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(WorkflowPermissions.DelegationView, c).ConfigureAwait(false); return await store.ListDelegationsAsync(delegateUserId, limit, c).ConfigureAwait(false); }, ct);
    }

    public Task<ApprovalDelegationDto> CreateAsync(CreateDelegationCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.DelegateUserId == Guid.Empty) throw Invalid("delegateUserId", "Required.");
        var types = (cmd.DocumentTypes ?? []).Select(x => x?.Trim() ?? "").Where(x => x.Length is >= 1 and <= 64).Distinct(StringComparer.Ordinal).ToArray();
        if (types.Length == 0) throw Invalid("documentTypes", "Required.");
        if (!DecimalText.TryParse(cmd.MaxAmount, 8, 20, out var maxAmt) || maxAmt <= 0m) throw Invalid("maxAmount", "> 0.");
        var cur = (cmd.CurrencyCode?.Trim() ?? "").ToUpperInvariant();
        if (cur.Length is < 3 or > 10) throw Invalid("currencyCode", "Invalid.");
        var days = cmd.DurationDays == 0 ? WorkflowMath.DefaultDelegationDays : cmd.DurationDays;
        if (days is < 1 or > WorkflowMath.MaxDelegationDays) throw new ErpException(PlatformErrors.InvalidField("durationDays", "wfl.delegation.duration_exceeded", "Max 30d."));
        var reason = string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Trim().Length > 500 ? throw Invalid("reason", "Max 500.") : cmd.Reason.Trim();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(WorkflowPermissions.DelegationCreate, ct).ConfigureAwait(false);
            if (await currencies.FindAsync(cur, ct).ConfigureAwait(false) is null) throw Invalid("currencyCode", "Unknown.");
            var delegator = scopes.Current.RequiredUser.Value;
            if (delegator == cmd.DelegateUserId) throw new ErpException(new ErpError("wfl.delegation.self_forbidden", ErrorKind.Forbidden, "Self forbidden."));
            var start = cmd.StartsAt ?? clock.UtcNow;
            if (start < clock.UtcNow.AddMinutes(-5)) throw Invalid("startsAt", "Retroactive forbidden.");
            var dto = new ApprovalDelegationDto(ids.NewId(), delegator, cmd.DelegateUserId, types, DecimalText.Format(maxAmt), cur, start, start.AddDays(days), "active", reason, null, null, 1);
            await store.InsertDelegationAsync(dto, maxAmt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("wfl.delegation.created", "wfl.delegation", dto.Id, "WFL-04", reason, After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "wfl.delegation", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<ApprovalDelegationDto> RevokeAsync(Guid delegationId, long expectedVersion, string reason, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500) throw Invalid("reason", "Max 500.");
        var clean = reason.Trim();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(WorkflowPermissions.DelegationRevoke, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetDelegationAsync(delegationId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("approval delegation"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "active") throw new ErpException(new ErpError("wfl.delegation.not_active", ErrorKind.Conflict, "Already inactive."));
            var now = clock.UtcNow;
            await store.RevokeDelegationAsync(cur, actor, now, ct).ConfigureAwait(false);
            var saved = await store.GetDelegationAsync(delegationId, ct).ConfigureAwait(false) ?? cur with { Status = "revoked", RevokedBy = actor, RevokedAt = now, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("wfl.delegation.revoked", "wfl.delegation", saved.Id, "WFL-04", clean, Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "wfl.delegation", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("wfl.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "wfl.input.invalid", m));
}
