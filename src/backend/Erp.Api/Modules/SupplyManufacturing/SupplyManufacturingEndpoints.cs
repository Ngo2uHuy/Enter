using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.SupplyManufacturing.Application;

namespace Erp.Api.Modules.SupplyManufacturing;

public sealed record CreateBinRequest(Guid WarehouseId, string ZoneCode, string BinCode, string MaxWeightKg, string HazardClass);
public sealed record PutawayRequest(string AddWeightKg, string ItemHazardClass);
public sealed record CreateShipmentRequest(string ShipmentNo, string Direction, string CarrierCode, string QuotedFreight, string CurrencyCode);
public sealed record UpdateTrackingRequest(string Status, int StatusSeq, string ActualFreight, string? PodReference);
public sealed record CreateMrpProposalRequest(string ProposalNo, string ProposalKind, Guid ItemId, Guid SiteId, string DemandSource, string GrossQty, string NetQty, DateOnly DueDate, string PeggingRef);
public sealed record CreateProductionOrderRequest(string OrderNo, Guid ItemId, Guid BomVersionId, Guid? RoutingVersionId, bool IsSubcontract, string PlannedQty);
public sealed record RecordInspectionRequest(string InspectionNo, string Stage, string SpecVersion, Guid ItemId, string LotNo, string MeasuredValue, string MinSpec, string MaxSpec);
public sealed record DispositionRequest(string Disposition);
public sealed record CreateMaintenanceWoRequest(string WorkOrderNo, Guid EquipmentId, string TriggerKind, string? FailureCode, string SpareCost, string LaborCost, int DowntimeMinutes);

[Capability("WMS-01"), Capability("SCM-01"), Capability("PLN-03"), Capability("MFG-03"), Capability("QMS-02"), Capability("MNT-04")]
public static class SupplyManufacturingEndpoints
{
    public static RouteGroupBuilder MapCompanySupplyManufacturing(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/supply-mfg").WithTags("SupplyManufacturing");
        g.MapGet("/wms/bins", async (SupplyManufacturingService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListBinsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListWmsBins");
        g.MapPost("/wms/bins", async (HttpContext http, SupplyManufacturingService h, CreateBinRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateBinAsync(b.WarehouseId, b.ZoneCode, b.BinCode, b.MaxWeightKg, b.HazardClass, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateWmsBin").RequireIdempotency("wms.bin.create").WithEntityVersion();
        g.MapPost("/wms/bins/{id:guid}/putaway", async (HttpContext http, SupplyManufacturingService h, Guid id, PutawayRequest b, CancellationToken ct) =>
        {
            var r = await h.PutawayToBinAsync(id, http.Request.RequireIfMatch(), b.AddWeightKg, b.ItemHazardClass, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("PutawayWmsBin").RequireIdempotency("wms.bin.putaway").WithEntityVersion(true);

        g.MapGet("/scm/shipments", async (SupplyManufacturingService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListShipmentsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListScmShipments");
        g.MapPost("/scm/shipments", async (HttpContext http, SupplyManufacturingService h, CreateShipmentRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateShipmentAsync(b.ShipmentNo, b.Direction, b.CarrierCode, b.QuotedFreight, b.CurrencyCode, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateScmShipment").RequireIdempotency("scm.shipment.create").WithEntityVersion();
        g.MapPost("/scm/shipments/{id:guid}/tracking", async (HttpContext http, SupplyManufacturingService h, Guid id, UpdateTrackingRequest b, CancellationToken ct) =>
        {
            var r = await h.UpdateShipmentTrackingAsync(id, http.Request.RequireIfMatch(), b.Status, b.StatusSeq, b.ActualFreight, b.PodReference, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("UpdateScmShipmentTracking").RequireIdempotency("scm.shipment.tracking").WithEntityVersion(true);

        g.MapPost("/pln/mrp-proposals", async (HttpContext http, SupplyManufacturingService h, CreateMrpProposalRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateMrpProposalAsync(b.ProposalNo, b.ProposalKind, b.ItemId, b.SiteId, b.DemandSource, b.GrossQty, b.NetQty, b.DueDate, b.PeggingRef, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateMrpProposal").RequireIdempotency("pln.mrp.create").WithEntityVersion();

        g.MapGet("/mfg/production-orders", async (SupplyManufacturingService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListProductionOrdersAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListProductionOrders");
        g.MapPost("/mfg/production-orders", async (HttpContext http, SupplyManufacturingService h, CreateProductionOrderRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateProductionOrderAsync(b.OrderNo, b.ItemId, b.BomVersionId, b.RoutingVersionId, b.IsSubcontract, b.PlannedQty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateProductionOrder").RequireIdempotency("mfg.po.create").WithEntityVersion();
        g.MapPost("/mfg/production-orders/{id:guid}/release", async (HttpContext http, SupplyManufacturingService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ReleaseProductionOrderAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ReleaseProductionOrder").RequireIdempotency("mfg.po.release").WithEntityVersion(true);

        g.MapPost("/qms/inspections", async (HttpContext http, SupplyManufacturingService h, RecordInspectionRequest b, CancellationToken ct) =>
        {
            var r = await h.RecordInspectionAsync(b.InspectionNo, b.Stage, b.SpecVersion, b.ItemId, b.LotNo, b.MeasuredValue, b.MinSpec, b.MaxSpec, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RecordQmsInspection").RequireIdempotency("qms.inspection.record").WithEntityVersion();
        g.MapPost("/qms/inspections/{id:guid}/disposition", async (HttpContext http, SupplyManufacturingService h, Guid id, DispositionRequest b, CancellationToken ct) =>
        {
            var r = await h.DispositionInspectionAsync(id, http.Request.RequireIfMatch(), b.Disposition, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("DispositionQmsInspection").RequireIdempotency("qms.inspection.disposition").WithEntityVersion(true);

        g.MapPost("/mnt/work-orders", async (HttpContext http, SupplyManufacturingService h, CreateMaintenanceWoRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateMaintenanceWorkOrderAsync(b.WorkOrderNo, b.EquipmentId, b.TriggerKind, b.FailureCode, b.SpareCost, b.LaborCost, b.DowntimeMinutes, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateMaintenanceWorkOrder").RequireIdempotency("mnt.wo.create").WithEntityVersion();
        return company;
    }
}
