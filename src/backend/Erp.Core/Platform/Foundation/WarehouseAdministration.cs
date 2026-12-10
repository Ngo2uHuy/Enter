using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Foundation;

[Capability("FND-04")]
public sealed class WarehouseAdministration(ITransactionRunner transactions, IOrgStructureStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit,
    IdempotencyCompletion idempotency, IAbacScopeEvaluator? abac = null)
{
    public Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(string? afterCode, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return ReadAsync(FoundationPermissions.WarehouseView, async c =>
        {
            var items = await store.ListWarehousesAsync(afterCode, limit, c).ConfigureAwait(false);
            if (abac is null) return items;
            var allowed = await abac.GetAllowedWarehouseIdsAsync(c).ConfigureAwait(false);
            return allowed is null ? items : items.Where(w => allowed.Contains(w.Id)).ToList();
        }, ct);
    }

    public Task<Warehouse> SaveWarehouseAsync(SaveWarehouseCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var code = ValidateCode(cmd.Code);
        var name = ValidateText(cmd.Name, "name", 200);
        if (cmd.WarehouseType is not ("standard" or "transit" or "quarantine" or "consignment")) throw Invalid("warehouseType", "Invalid warehouseType.");
        if (cmd.State is not ("active" or "inactive")) throw Invalid("state", "Invalid state.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(cmd.Id is null ? FoundationPermissions.WarehouseCreate : FoundationPermissions.WarehouseEdit, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
            {
                if (replay.ErrorCode is not null) throw new ErpException(new ErpError(replay.ErrorCode, ErrorKind.BusinessRule, replay.ErrorMessage ?? "Rejected."));
                return await store.GetWarehouseAsync(replay.ResourceId ?? Guid.Empty, ct).ConfigureAwait(false) ?? throw Missing("warehouse");
            }
            if (cmd.OrgUnitId is { } uid && await store.GetOrgUnitAsync(uid, ct).ConfigureAwait(false) is null) throw Missing("org unit");
            if (cmd.Id is { } existingId)
            {
                var cur = await store.GetWarehouseAsync(existingId, ct).ConfigureAwait(false) ?? throw Missing("warehouse");
                if (cmd.Version is null) throw new ErpException(PlatformErrors.VersionRequired());
                if (cur.Version != cmd.Version.Value) throw new ErpException(PlatformErrors.VersionMismatch());
                var next = cur with { Code = code, Name = name, OrgUnitId = cmd.OrgUnitId, WarehouseType = cmd.WarehouseType, AllowNegativeStock = cmd.AllowNegativeStock, State = cmd.State };
                await store.UpdateWarehouseAsync(next, ct).ConfigureAwait(false);
                var saved = await store.GetWarehouseAsync(existingId, ct).ConfigureAwait(false) ?? next;
                await audit.WriteAsync(new AuditEntry("fnd.warehouse.updated", "fnd.warehouse", saved.Id, "FND-04", "Update warehouse", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
                await idempotency.CompleteAsync(new(200, "fnd.warehouse", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
                return saved;
            }
            var created = new Warehouse(ids.NewId(), code, name, cmd.OrgUnitId, null, cmd.WarehouseType, cmd.AllowNegativeStock, cmd.State, 1);
            await store.InsertWarehouseAsync(created, ct).ConfigureAwait(false);
            var ins = await store.GetWarehouseAsync(created.Id, ct).ConfigureAwait(false) ?? created;
            await audit.WriteAsync(new AuditEntry("fnd.warehouse.created", "fnd.warehouse", ins.Id, "FND-04", "Create warehouse", After: JsonSerializer.SerializeToElement(ins)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fnd.warehouse", ins.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return ins;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<WarehouseLocation>> ListLocationsAsync(Guid warehouseId, string? afterCode, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return ReadAsync(FoundationPermissions.WarehouseView, async c =>
        {
            _ = await store.GetWarehouseAsync(warehouseId, c).ConfigureAwait(false) ?? throw Missing("warehouse");
            return await store.ListLocationsAsync(warehouseId, afterCode, limit, c).ConfigureAwait(false);
        }, ct);
    }

    public Task<WarehouseLocation> CreateLocationAsync(CreateWarehouseLocationCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var code = ValidateCode(cmd.Code);
        var name = ValidateText(cmd.Name, "name", 200);
        if (cmd.LocationType is not ("storage" or "receiving" or "shipping" or "staging" or "quarantine")) throw Invalid("locationType", "Invalid locationType.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(FoundationPermissions.WarehouseCreate, ct).ConfigureAwait(false);
            _ = await store.GetWarehouseAsync(cmd.WarehouseId, ct).ConfigureAwait(false) ?? throw Missing("warehouse");
            var loc = new WarehouseLocation(ids.NewId(), cmd.WarehouseId, code, name, cmd.LocationType, "active", 1);
            await store.InsertLocationAsync(loc, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fnd.warehouse_location.created", "fnd.warehouse", loc.Id, "FND-04", "Create warehouse location", After: JsonSerializer.SerializeToElement(loc)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fnd.warehouse_location", loc.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return loc;
        }, cancellationToken);
    }

    private void RequireCompanyScope() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("fnd.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey perm, Func<CancellationToken, Task<T>> work, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompanyScope(); await permissions.RequireAsync(perm, c).ConfigureAwait(false); return await work(c).ConfigureAwait(false); }, ct);
    private static string ValidateCode(string? v) { var s = v?.Trim().ToUpperInvariant() ?? ""; if (s.Length is < 2 or > 50 || !s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')) throw Invalid("code", "Code 2..50 ASCII."); return s; }
    private static string ValidateText(string? v, string f, int max) { if (string.IsNullOrWhiteSpace(v) || v.Trim().Length > max) throw Invalid(f, $"Max {max}."); return v.Trim(); }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "fnd.input.invalid", m));
    private static ErpException Missing(string t) => new(PlatformErrors.NotFound(t));
}
