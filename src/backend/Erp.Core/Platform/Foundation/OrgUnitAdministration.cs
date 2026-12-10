using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Foundation;

[Capability("FND-03")]
[Capability("FND-05")]
public sealed class OrgUnitAdministration(ITransactionRunner transactions, IOrgStructureStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit,
    IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<OrgUnit>> ListOrgUnitsAsync(DateOnly? asOf, string? afterCode, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return ReadAsync(FoundationPermissions.OrgUnitView, c => store.ListOrgUnitsAsync(asOf, afterCode, limit, c), ct);
    }

    public Task<IReadOnlyList<CompanyMemberView>> ListCompanyMembersAsync(Guid? afterId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return ReadAsync(FoundationPermissions.MembershipView, c => store.ListCompanyMembersAsync(afterId, limit, c), ct);
    }

    public Task<OrgUnit> SaveOrgUnitAsync(SaveOrgUnitCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var code = ValidateCode(cmd.Code);
        var name = ValidateText(cmd.Name, "name", 200);
        if (cmd.UnitType is not ("branch" or "site" or "department" or "cost_center")) throw Invalid("unitType", "Invalid unitType.");
        if (cmd.State is not ("active" or "inactive")) throw Invalid("state", "Invalid state.");
        if (cmd.EffectiveTo is { } end && end < cmd.EffectiveFrom) throw Invalid("effectiveTo", "effectiveTo < effectiveFrom.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(cmd.Id is null ? FoundationPermissions.OrgUnitCreate : FoundationPermissions.OrgUnitEdit, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } r)
            {
                if (r.ErrorCode is not null) throw new ErpException(new ErpError(r.ErrorCode, ErrorKind.BusinessRule, r.ErrorMessage ?? "Rejected."));
                return await store.GetOrgUnitAsync(r.ResourceId ?? Guid.Empty, ct).ConfigureAwait(false) ?? throw Missing("org unit");
            }
            var id = cmd.Id ?? ids.NewId();
            if (cmd.ParentId == id) throw Cycle();
            if (cmd.ParentId is { } pid)
            {
                _ = await store.GetOrgUnitAsync(pid, ct).ConfigureAwait(false) ?? throw Missing("parent org unit");
                if (await store.WouldCreateOrgCycleAsync(id, pid, ct).ConfigureAwait(false)) throw Cycle();
            }
            return await PersistAsync(cmd, id, code, name, string.IsNullOrWhiteSpace(cmd.TaxRegistration) ? null : cmd.TaxRegistration.Trim(), ct).ConfigureAwait(false);
        }, cancellationToken);
    }

    private async Task<OrgUnit> PersistAsync(SaveOrgUnitCommand cmd, Guid id, string code, string name, string? tax, CancellationToken ct)
    {
        if (cmd.Id is { } existingId)
        {
            var cur = await store.GetOrgUnitAsync(existingId, ct).ConfigureAwait(false) ?? throw Missing("org unit");
            if (cmd.Version is null) throw new ErpException(PlatformErrors.VersionRequired());
            if (cur.Version != cmd.Version.Value) throw new ErpException(PlatformErrors.VersionMismatch());
            var next = cur with { Code = code, Name = name, UnitType = cmd.UnitType, ParentId = cmd.ParentId, TaxRegistration = tax, State = cmd.State, EffectiveFrom = cmd.EffectiveFrom, EffectiveTo = cmd.EffectiveTo };
            await store.UpdateOrgUnitAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetOrgUnitAsync(existingId, ct).ConfigureAwait(false) ?? next;
            await audit.WriteAsync(new AuditEntry("fnd.org_unit.updated", "fnd.org_unit", saved.Id, "FND-03", "Update org unit", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fnd.org_unit", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }
        var created = new OrgUnit(id, code, name, cmd.UnitType, cmd.ParentId, null, tax, cmd.State, cmd.EffectiveFrom, cmd.EffectiveTo, 1);
        await store.InsertOrgUnitAsync(created, ct).ConfigureAwait(false);
        var ins = await store.GetOrgUnitAsync(id, ct).ConfigureAwait(false) ?? created;
        await audit.WriteAsync(new AuditEntry("fnd.org_unit.created", "fnd.org_unit", ins.Id, "FND-03", "Create org unit", After: JsonSerializer.SerializeToElement(ins)), ct).ConfigureAwait(false);
        await idempotency.CompleteAsync(new(201, "fnd.org_unit", ins.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
        return ins;
    }

    private void RequireCompanyScope() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("fnd.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey perm, Func<CancellationToken, Task<T>> work, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompanyScope(); await permissions.RequireAsync(perm, c).ConfigureAwait(false); return await work(c).ConfigureAwait(false); }, ct);
    private static string ValidateCode(string? v) { var s = v?.Trim().ToUpperInvariant() ?? ""; if (s.Length is < 2 or > 50 || !s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')) throw Invalid("code", "Code 2..50 ASCII."); return s; }
    private static string ValidateText(string? v, string f, int max) { if (string.IsNullOrWhiteSpace(v) || v.Trim().Length > max) throw Invalid(f, $"Max {max}."); return v.Trim(); }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "fnd.input.invalid", m));
    private static ErpException Missing(string t) => new(PlatformErrors.NotFound(t));
    private static ErpException Cycle() => new(new ErpError("fnd.org_unit.cycle_detected", ErrorKind.BusinessRule, "Org unit cycle detected."));
}
