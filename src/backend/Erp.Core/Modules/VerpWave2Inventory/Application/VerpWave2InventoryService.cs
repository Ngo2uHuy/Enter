using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Paging;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpWave2Inventory.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.VerpWave2Inventory.Application;

public interface IVerpWave2InventoryStore
{
    Task<IReadOnlyList<ProductBomDto>> ListAllBomsAsync(CancellationToken ct);
    Task<PagedResult<ProductBomDto>> ListBomsAsync(PageRequest page, CancellationToken ct);
    Task InsertBomAsync(ProductBomDto d, decimal baseQty, IReadOnlyList<(string Comp, decimal Qty, decimal Scrap)> lines, Guid actor, CancellationToken ct);
    Task<PagedResult<StockRequirementDto>> ListStockRequirementsAsync(PageRequest page, CancellationToken ct);
    Task<StockRequirementDto?> GetStockRequirementAsync(Guid id, CancellationToken ct);
    Task InsertStockRequirementAsync(StockRequirementDto d, decimal qty, CancellationToken ct);
    Task UpdateStockRequirementAsync(Guid id, string status, Guid approvedBy, long version, CancellationToken ct);
    Task FulfillStockRequirementAsync(Guid id, decimal fulfilledQty, string status, long version, CancellationToken ct);
    Task<PagedResult<WarehouseZoneBinDto>> ListZoneBinsAsync(PageRequest page, CancellationToken ct);
    Task InsertZoneBinAsync(WarehouseZoneBinDto d, decimal cap, Guid actor, CancellationToken ct);
    Task<PagedResult<StockTakePeriodDto>> ListStockTakesAsync(PageRequest page, CancellationToken ct);
    Task<StockTakePeriodDto?> GetStockTakeAsync(Guid id, CancellationToken ct);
    Task InsertStockTakeAsync(StockTakePeriodDto d, decimal book, decimal counted, decimal variance, CancellationToken ct);
    Task UpdateStockTakeAsync(Guid id, string status, Guid confirmedBy, long version, CancellationToken ct);
}

public static class VerpBomMath
{
    public static IReadOnlyList<ExplodedMaterialDto> ExplodeFlat(string rootItemCode, decimal targetQty, IReadOnlyDictionary<string, ProductBomDto> bomByParent)
    {
        if (targetQty <= 0m) throw new ErpException(PlatformErrors.InvalidField("targetQty", "inv.bom.invalid_qty", "Target qty must be > 0."));
        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Recurse(string itemCode, decimal qty)
        {
            if (!bomByParent.TryGetValue(itemCode, out var bom))
            {
                totals[itemCode] = totals.GetValueOrDefault(itemCode) + qty;
                return;
            }
            if (!visiting.Add(itemCode))
                throw new ErpException(new ErpError("inv.bom.cycle_detected", ErrorKind.Validation, $"BOM cycle detected at {itemCode}."));
            var baseQty = DecimalText.TryParse(bom.BaseOutputQty, 8, 20, out var bq) && bq > 0m ? bq : 1m;
            var factor = RoundingPolicy.Divide(qty, baseQty, "bomFactor");
            foreach (var line in bom.Lines)
            {
                var lq = DecimalText.TryParse(line.QtyPerBase, 8, 20, out var q) ? q : 0m;
                var sc = DecimalText.TryParse(line.ScrapRatePct, 8, 20, out var s) ? s : 0m;
                var gross = RoundingPolicy.Multiply(RoundingPolicy.Multiply(factor, lq, "bomLine"), 1m + RoundingPolicy.Divide(sc, 100m, "scrap"), "bomGross");
                Recurse(line.ComponentItemCode, gross);
            }
            visiting.Remove(itemCode);
        }

        Recurse(rootItemCode, targetQty);
        return totals.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => new ExplodedMaterialDto(kv.Key, DecimalText.Format(RoundingPolicy.Default.Round(kv.Value, 4)))).ToList();
    }
}

[Capability("INV-02"), Capability("INV-05"), Capability("WMS-01")]
public sealed class VerpWave2InventoryService(
    ITransactionRunner transactions, IVerpWave2InventoryStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IdempotencyCompletion idempotency)
{
    public Task<PagedResult<ProductBomDto>> ListBomsAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.BomManage, ct).ConfigureAwait(false); return await store.ListBomsAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<ProductBomDto> CreateBomAsync(string bomCode, string parentItemCode, string baseOutputQty, IReadOnlyList<BomLineDto> lines, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.BomManage, ct).ConfigureAwait(false);
            var bq = ParseDec(baseOutputQty, "baseOutputQty");
            if (bq <= 0m || lines.Count == 0) throw new ErpException(PlatformErrors.InvalidField("lines", "inv.bom.invalid", "BOM requires baseOutputQty > 0 and at least 1 line."));
            if (lines.Any(l => string.Equals(l.ComponentItemCode.Trim(), parentItemCode.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new ErpException(new ErpError("inv.bom.self_reference", ErrorKind.Validation, "BOM component cannot equal parent."));
            var parsed = lines.Select(l => (l.ComponentItemCode.Trim(), ParseDec(l.QtyPerBase, "qtyPerBase"), ParseDec(l.ScrapRatePct, "scrapRatePct"))).ToList();
            var dto = new ProductBomDto(ids.NewId(), bomCode.Trim(), parentItemCode.Trim(), 1, DecimalText.Format(bq), true, lines, 1);
            await store.InsertBomAsync(dto, bq, parsed, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<ExplodedMaterialDto>> ExplodeBomAsync(string rootItemCode, string targetQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.BomManage, ct).ConfigureAwait(false);
            var q = ParseDec(targetQty, "targetQty");
            var boms = await store.ListAllBomsAsync(ct).ConfigureAwait(false);
            var map = boms.Where(b => b.IsActive).GroupBy(b => b.ParentItemCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.VersionNo).First(), StringComparer.OrdinalIgnoreCase);
            return VerpBomMath.ExplodeFlat(rootItemCode.Trim(), q, map);
        }, ct0);

    public Task<PagedResult<StockRequirementDto>> ListStockRequirementsAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.StockReqManage, ct).ConfigureAwait(false); return await store.ListStockRequirementsAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<StockRequirementDto> CreateStockRequirementAsync(string reqNo, string reqKind, string warehouseCode, string itemCode, string requestedQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.StockReqManage, ct).ConfigureAwait(false);
            var q = ParseDec(requestedQty, "requestedQty");
            if (reqKind is not ("inbound" or "outbound") || q <= 0m) throw new ErpException(PlatformErrors.InvalidField("reqKind", "inv.stock_req.invalid", "Invalid stock requirement."));
            var dto = new StockRequirementDto(ids.NewId(), reqNo.Trim(), reqKind, warehouseCode.Trim(), itemCode.Trim(), DecimalText.Format(q), "0", "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertStockRequirementAsync(dto, q, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<StockRequirementDto> ApproveStockRequirementAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.StockReqApprove, ct).ConfigureAwait(false);
            var req = await store.GetStockRequirementAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("StockRequirement"));
            var actor = scopes.Current.RequiredUser.Value;
            if (req.CreatedBy == actor) throw new ErpException(new ErpError("inv.stock_req.sod_violation", ErrorKind.Forbidden, "Approver must differ from creator (SoD)."));
            await store.UpdateStockRequirementAsync(id, "approved", actor, expectedVersion, ct).ConfigureAwait(false);
            var updated = req with { Status = "approved", ApprovedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "inv.record", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, ct0);

    public Task<StockRequirementDto> FulfillStockRequirementAsync(Guid id, long expectedVersion, string addQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.StockReqManage, ct).ConfigureAwait(false);
            var req = await store.GetStockRequirementAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("StockRequirement"));
            if (req.Status != "approved") throw new ErpException(new ErpError("inv.stock_req.not_approved", ErrorKind.Conflict, "Only approved stock requirements can be fulfilled."));
            var requested = ParseDec(req.RequestedQty, "requestedQty");
            var already = ParseDec(req.FulfilledQty, "fulfilledQty");
            var delta = ParseDec(addQty, "addQty");
            if (delta <= 0m || already + delta > requested)
                throw new ErpException(PlatformErrors.InvalidField("addQty", "inv.stock_req.exceed_requested", "Fulfilled quantity must be > 0 and <= requested quantity."));
            var nextFulfilled = RoundingPolicy.Default.Round(already + delta, 4);
            var nextStatus = nextFulfilled >= requested ? "fulfilled" : "approved";
            await store.FulfillStockRequirementAsync(id, nextFulfilled, nextStatus, expectedVersion, ct).ConfigureAwait(false);
            var updated = req with { FulfilledQty = DecimalText.Format(nextFulfilled), Status = nextStatus, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "inv.record", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, ct0);

    public Task<PagedResult<WarehouseZoneBinDto>> ListZoneBinsAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.LayoutManage, ct).ConfigureAwait(false); return await store.ListZoneBinsAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<WarehouseZoneBinDto> CreateZoneBinAsync(string warehouseCode, string zoneCode, string aisleCode, string rackCode, string binCode, string maxCapacityQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.LayoutManage, ct).ConfigureAwait(false);
            var cap = ParseDec(maxCapacityQty, "maxCapacityQty");
            var dto = new WarehouseZoneBinDto(ids.NewId(), warehouseCode.Trim(), zoneCode.Trim(), aisleCode.Trim(), rackCode.Trim(), binCode.Trim(), DecimalText.Format(cap), true, 1);
            await store.InsertZoneBinAsync(dto, cap, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<PagedResult<StockTakePeriodDto>> ListStockTakesAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.StockTakeConfirm, ct).ConfigureAwait(false); return await store.ListStockTakesAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<StockTakePeriodDto> CreateStockTakeAsync(string takeNo, string periodYm, string warehouseCode, string zoneCode, string itemCode, string bookQty, string countedQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.StockTakeConfirm, ct).ConfigureAwait(false);
            var bq = ParseDec(bookQty, "bookQty"); var cq = ParseDec(countedQty, "countedQty");
            var vq = RoundingPolicy.Default.Round(cq - bq, 4);
            var dto = new StockTakePeriodDto(ids.NewId(), takeNo.Trim(), periodYm.Trim(), warehouseCode.Trim(), zoneCode.Trim(), itemCode.Trim(), DecimalText.Format(bq), DecimalText.Format(cq), DecimalText.Format(vq), "submitted", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertStockTakeAsync(dto, bq, cq, vq, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.record", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<StockTakePeriodDto> ConfirmStockTakeAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpWave2InventoryPermissions.StockTakeConfirm, ct).ConfigureAwait(false);
            var take = await store.GetStockTakeAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("StockTakePeriod"));
            var actor = scopes.Current.RequiredUser.Value;
            if (take.CreatedBy == actor) throw new ErpException(new ErpError("inv.stock_take.sod_violation", ErrorKind.Forbidden, "Accounting confirmer must differ from counter (SoD)."));
            await store.UpdateStockTakeAsync(id, "accounting_confirmed", actor, expectedVersion, ct).ConfigureAwait(false);
            var updated = take with { Status = "accounting_confirmed", AccountingConfirmedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "inv.record", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, ct0);

    private void RequireCompany() { _ = scopes.Current.RequiredTenant; _ = scopes.Current.RequiredCompany; }
    private static decimal ParseDec(string raw, string field) =>
        DecimalText.TryParse(raw, 8, 20, out var d) ? d : throw new ErpException(PlatformErrors.InvalidField(field, "platform.invalid_decimal", "Invalid decimal value."));
}
