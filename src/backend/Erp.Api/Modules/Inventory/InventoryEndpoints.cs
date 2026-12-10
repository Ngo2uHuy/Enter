using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Inventory.Application;

namespace Erp.Api.Modules.Inventory;

public sealed record PostMovementRequest(DateOnly PostingDate, Guid WarehouseId, Guid ItemId, string MovementType, string Direction, string Quantity, string UnitCost, string CurrencyCode, string SourceType, Guid SourceId, long SourceLineNo, string? LotSerialRef, string? CostingMethod);
public sealed record CreateCostPolicyRequest(string Code, string ItemGroup, string CostingMethod, bool AllowNegativeStock, DateOnly EffectiveFrom);
public sealed record RunCostingRequest(string PeriodKey, string CostingMethod, string RunKind, string RecomputedCost, string PostedCost);
public sealed record CreateTransferRequest(string TransferNo, Guid FromWarehouseId, Guid ToWarehouseId, Guid ItemId, string Quantity, DateOnly TransferDate);
public sealed record IssueTransferDocRequest(Guid TransferId, string SeriesCode, string RequestRef, string TransportInfo);
public sealed record CreateAdjustmentRequest(Guid WarehouseId, Guid ItemId, DateOnly AdjustmentDate, string QuantityDelta, string UnitCost, string ReasonCode, string Reason);
public sealed record FreezeCountRequest(Guid WarehouseId, Guid ItemId, DateOnly CountDate);
public sealed record RecordCountRequest(string CountedQty);

[Capability("INV-01")]
[Capability("INV-02")]
[Capability("INV-06")]
public static class InventoryEndpoints
{
    public static RouteGroupBuilder MapCompanyInventory(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/inventory").WithTags("Inventory");
        g.MapGet("/stock", async (InventoryStockService h, Guid? warehouseId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListBalancesAsync(warehouseId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListStockBalances");
        g.MapGet("/movements", async (InventoryStockService h, Guid? warehouseId, Guid? itemId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListMovementsAsync(warehouseId, itemId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListStockMovements");
        g.MapPost("/movements", async (HttpContext http, InventoryStockService h, PostMovementRequest b, CancellationToken ct) =>
        {
            var r = await h.PostMovementAsync(b.PostingDate, b.WarehouseId, b.ItemId, b.MovementType, b.Direction, b.Quantity, b.UnitCost, b.CurrencyCode, b.SourceType, b.SourceId, b.SourceLineNo, b.LotSerialRef, b.CostingMethod ?? "moving_average", ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("PostStockMovement").RequireIdempotency("inv.movement.post");

        g.MapGet("/costing/policies", async (InventoryCostingService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPoliciesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCostPolicies");
        g.MapPost("/costing/policies", async (HttpContext http, InventoryCostingService h, CreateCostPolicyRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePolicyAsync(b.Code, b.ItemGroup, b.CostingMethod, b.AllowNegativeStock, b.EffectiveFrom, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateCostPolicy").RequireIdempotency("inv.cost_policy.create").WithEntityVersion();
        g.MapPost("/costing/policies/{id:guid}/approve", async (HttpContext http, InventoryCostingService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApprovePolicyAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveCostPolicy").RequireIdempotency("inv.cost_policy.approve").WithEntityVersion(true);
        g.MapGet("/costing/runs", async (InventoryCostingService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListRunsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCostRuns");
        g.MapPost("/costing/runs", async (HttpContext http, InventoryCostingService h, RunCostingRequest b, CancellationToken ct) =>
        {
            var r = await h.RunCostingAsync(b.PeriodKey, b.CostingMethod, b.RunKind, b.RecomputedCost, b.PostedCost, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RunInventoryCosting").RequireIdempotency("inv.cost_run.run").WithEntityVersion();

        InventoryOpsEndpoints.Map(g);
        return company;
    }
}
