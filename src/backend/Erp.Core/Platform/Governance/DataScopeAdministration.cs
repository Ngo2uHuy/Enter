using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Foundation;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Governance;

[Capability("IAM-04")]
public sealed class DataScopeAdministration(ITransactionRunner transactions, IGovernanceStore store,
    IIamAdministrationStore iam, IOrgStructureStore orgStore, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<DataScopeGrant>> ListAsync(Guid? membershipId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return transactions.ReadAsync(async c =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(GovernancePermissions.ScopeView, c).ConfigureAwait(false);
            return await store.ListDataScopesAsync(membershipId, limit, c).ConfigureAwait(false);
        }, ct);
    }

    public Task<DataScopeGrant> GrantAsync(CreateDataScopeCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.ScopeKind is not ("branch" or "warehouse" or "own")) throw Invalid("scopeKind", "Invalid scopeKind.");
        if (string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Trim().Length > 500) throw Invalid("reason", "Max 500.");
        if ((cmd.ScopeKind == "branch" && (cmd.OrgUnitId is null || cmd.WarehouseId is not null))
            || (cmd.ScopeKind == "warehouse" && (cmd.WarehouseId is null || cmd.OrgUnitId is not null))
            || (cmd.ScopeKind == "own" && (cmd.OrgUnitId is not null || cmd.WarehouseId is not null)))
            throw Invalid("scopeKind", "Target does not match scopeKind.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(GovernancePermissions.ScopeConfigure, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
                return await store.GetDataScopeAsync(replay.ResourceId ?? Guid.Empty, ct).ConfigureAwait(false) ?? throw Missing("data scope");
            var member = await iam.GetMemberAsync(cmd.MembershipId, ct).ConfigureAwait(false) ?? throw Missing("membership");
            if (member.State != "active") throw new ErpException(new ErpError("iam.scope.member_inactive", ErrorKind.Conflict, "Inactive member."));
            if (cmd.OrgUnitId is { } orgId && await orgStore.GetOrgUnitAsync(orgId, ct).ConfigureAwait(false) is null) throw Missing("org unit");
            if (cmd.WarehouseId is { } whId && await orgStore.GetWarehouseAsync(whId, ct).ConfigureAwait(false) is null) throw Missing("warehouse");
            var grant = new DataScopeGrant(ids.NewId(), cmd.MembershipId, member.DisplayName, cmd.ScopeKind,
                cmd.OrgUnitId, null, cmd.WarehouseId, null, "active", scopes.Current.RequiredUser.Value, cmd.Reason.Trim(), 1);
            await store.InsertDataScopeAsync(grant, ct).ConfigureAwait(false);
            var saved = await store.GetDataScopeAsync(grant.Id, ct).ConfigureAwait(false) ?? grant;
            await audit.WriteAsync(new AuditEntry("iam.data_scope.granted", "iam.data_scope", saved.Id, "IAM-04", cmd.Reason.Trim(), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "iam.data_scope", saved.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    public Task<DataScopeGrant> RevokeAsync(Guid id, long version, string reason, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500) throw Invalid("reason", "Max 500.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(GovernancePermissions.ScopeConfigure, ct).ConfigureAwait(false);
            if (idempotency.Replay is not null)
                return await store.GetDataScopeAsync(id, ct).ConfigureAwait(false) ?? throw Missing("data scope");
            var cur = await store.GetDataScopeAsync(id, ct).ConfigureAwait(false) ?? throw Missing("data scope");
            if (cur.Version != version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State != "active") throw new ErpException(new ErpError("iam.scope.conflict", ErrorKind.Conflict, "Already revoked."));
            await store.RevokeDataScopeAsync(cur, reason.Trim(), ct).ConfigureAwait(false);
            var updated = await store.GetDataScopeAsync(id, ct).ConfigureAwait(false) ?? cur with { State = "revoked", Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("iam.data_scope.revoked", "iam.data_scope", id, "IAM-04", reason.Trim(), Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(updated)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "iam.data_scope", id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, cancellationToken);
    }

    private void RequireCompanyScope() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("iam.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "iam.input.invalid", m));
    private static ErpException Missing(string t) => new(PlatformErrors.NotFound(t));
}
