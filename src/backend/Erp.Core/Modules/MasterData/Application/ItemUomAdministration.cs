using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.MasterData.Application;

[Capability("MDM-02")]
[Capability("MDM-03")]
public sealed class ItemUomAdministration(ITransactionRunner transactions, IItemUomStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<UomDto>> ListUomsAsync(string? afterCode, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return ReadAsync(MasterDataPermissions.UomView, c => store.ListUomsAsync(afterCode, limit, c), ct);
    }

    public Task<UomDto> CreateUomAsync(CreateUomCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var code = ValidateCode(cmd.Code);
        var name = ValidateText(cmd.Name, "name", 100);
        var cat = ValidateText(cmd.Category, "category", 50);
        if (cmd.DecimalPrecision is < 0 or > 8) throw Invalid("decimalPrecision", "0..8.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(MasterDataPermissions.UomConfigure, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } r)
                return await store.GetUomAsync(r.ResourceId ?? Guid.Empty, ct).ConfigureAwait(false) ?? throw Missing("uom");
            var uom = new UomDto(ids.NewId(), code, name, cat, cmd.DecimalPrecision, "active", 1);
            await store.InsertUomAsync(uom, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mdm.uom.created", "mdm.uom", uom.Id, "MDM-03", "Create UOM", After: JsonSerializer.SerializeToElement(uom)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mdm.uom", uom.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return uom;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<ItemDto>> ListItemsAsync(string? afterSku, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return ReadAsync(MasterDataPermissions.ItemView, c => store.ListItemsAsync(afterSku, limit, c), ct);
    }

    public Task<ItemDto> SaveItemAsync(SaveItemCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var sku = ValidateCode(cmd.Sku);
        var name = ValidateText(cmd.Name, "name", 200);
        if (cmd.ItemType is not ("goods" or "material" or "finished" or "tool" or "service")) throw Invalid("itemType", "Invalid.");
        if (cmd.ValuationMethod is not ("moving_average" or "fifo" or "periodic_average" or "specific")) throw Invalid("valuationMethod", "Invalid.");
        if (cmd.Status is not ("active" or "discontinued")) throw Invalid("status", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            var perm = cmd.Id is null ? MasterDataPermissions.ItemCreate : (cmd.Status == "discontinued" ? MasterDataPermissions.ItemDeactivate : MasterDataPermissions.ItemEdit);
            await permissions.RequireAsync(perm, ct).ConfigureAwait(false);
            var uom = await store.GetUomAsync(cmd.BaseUomId, ct).ConfigureAwait(false) ?? throw Missing("uom");
            if (cmd.Id is { } id)
            {
                var cur = await store.GetItemAsync(id, ct).ConfigureAwait(false) ?? throw Missing("item");
                if (cmd.Version is null) throw new ErpException(PlatformErrors.VersionRequired());
                if (cur.Version != cmd.Version.Value) throw new ErpException(PlatformErrors.VersionMismatch());
                var next = cur with { Sku = sku, Name = name, ItemType = cmd.ItemType, CategoryCode = Clean(cmd.CategoryCode), BaseUomId = uom.Id, BaseUomCode = uom.Code, ValuationMethod = cmd.ValuationMethod, DefaultInventoryRole = Clean(cmd.DefaultInventoryRole), DefaultRevenueRole = Clean(cmd.DefaultRevenueRole), DefaultCogsRole = Clean(cmd.DefaultCogsRole), Status = cmd.Status };
                await store.UpdateItemAsync(next, ct).ConfigureAwait(false);
                var saved = await store.GetItemAsync(id, ct).ConfigureAwait(false) ?? next;
                await audit.WriteAsync(new AuditEntry("mdm.item.updated", "mdm.item", saved.Id, "MDM-02", "Update item", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
                await idempotency.CompleteAsync(new(200, "mdm.item", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
                return saved;
            }
            var created = new ItemDto(ids.NewId(), sku, name, cmd.ItemType, Clean(cmd.CategoryCode), uom.Id, uom.Code, cmd.ValuationMethod, Clean(cmd.DefaultInventoryRole), Clean(cmd.DefaultRevenueRole), Clean(cmd.DefaultCogsRole), cmd.Status, 1);
            await store.InsertItemAsync(created, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mdm.item.created", "mdm.item", created.Id, "MDM-02", "Create item", After: JsonSerializer.SerializeToElement(created)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mdm.item", created.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return created;
        }, cancellationToken);
    }

    public Task<ItemUomConversionDto> CreateConversionAsync(CreateItemConversionCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.FromUomId == cmd.ToUomId) throw Invalid("toUomId", "FromUom != ToUom.");
        if (cmd.RoundingScale is < 0 or > 8) throw Invalid("roundingScale", "0..8.");
        if (!DecimalText.TryParse(cmd.Factor, 8, 20, out var factor) || factor <= 0m) throw Invalid("factor", "Positive decimal.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(MasterDataPermissions.UomConfigure, ct).ConfigureAwait(false);
            _ = await store.GetItemAsync(cmd.ItemId, ct).ConfigureAwait(false) ?? throw Missing("item");
            var fromUom = await store.GetUomAsync(cmd.FromUomId, ct).ConfigureAwait(false) ?? throw Missing("from uom");
            var toUom = await store.GetUomAsync(cmd.ToUomId, ct).ConfigureAwait(false) ?? throw Missing("to uom");
            var conv = new ItemUomConversionDto(ids.NewId(), cmd.ItemId, fromUom.Id, fromUom.Code, toUom.Id, toUom.Code, DecimalText.Format(factor), cmd.RoundingScale, "active", 1);
            await store.InsertConversionAsync(conv, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mdm.uom_conversion.created", "mdm.item", conv.ItemId, "MDM-03", "Create UOM conversion", After: JsonSerializer.SerializeToElement(conv)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mdm.uom_conversion", conv.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return conv;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<ItemUomConversionDto>> ListConversionsAsync(Guid itemId, CancellationToken ct)
        => ReadAsync(MasterDataPermissions.UomView, c => store.ListConversionsAsync(itemId, c), ct);

    private void RequireTenantScope() { if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null) throw new ErpException(PlatformErrors.Forbidden("mdm.tenant_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireTenantScope(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
    private static string ValidateCode(string? v) { var s = v?.Trim().ToUpperInvariant() ?? ""; if (s.Length is < 2 or > 50 || !s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')) throw Invalid("code", "2..50 ASCII."); return s; }
    private static string ValidateText(string? v, string f, int max) { if (string.IsNullOrWhiteSpace(v) || v.Trim().Length > max) throw Invalid(f, $"Max {max}."); return v.Trim(); }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "mdm.input.invalid", m));
    private static ErpException Missing(string t) => new(PlatformErrors.NotFound(t));
}
