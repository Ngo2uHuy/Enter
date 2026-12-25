using Erp.Api.Http;
using Erp.BuildingBlocks.Paging;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpPractices.Application;
using Erp.Core.Modules.VerpPractices.Contracts;

namespace Erp.Api.Modules.VerpPractices;

public sealed record CreateReservationRequest(string ReservationNo, string SourceKind, string SourceRefNo, string WarehouseCode, string ItemCode, int PriorityLevel, string RequestedQty, string AvailableQty, DateOnly? DeliveryDueDate, DateTimeOffset? ExpiresAt);
public sealed record AddSubstituteRequest(string PrimaryItemCode, string SubstituteItemCode, string ConversionRate, int PriorityOrder);
public sealed record ComputeSnapshotRequest(string ProductionOrderNo, string ItemCode, string PlannedQty, string IssuedQty, string ReturnedQty, string WipTransferExcludedQty, string ActualMaterialCost, string FallbackReceiptUnitCost);
public sealed record RecordQcBatchRequest(string BatchNo, string FlowType, string EntryMode, string ItemCode, string LotNo, string AqlLevel, string InspectedQty, IReadOnlyList<QcCriterionInput> Criteria);
public sealed record ApproveQcBatchRequest(string Disposition);
public sealed record UpsertOrderProgressRequest(string OrderNo, int LineNo, string ItemCode, int PriorityLevel, string OrderedQty, string ReservedQty, string DeliveredQty, string InvoicedQty, DateOnly? DeliveryDueDate);

[Capability("INV-02"), Capability("MFG-04"), Capability("QMS-02"), Capability("SAL-05")]
public static class VerpPracticesEndpoints
{
    public static RouteGroupBuilder MapCompanyVerpPractices(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/operations-practices").WithTags("VerpBusinessPractices");

        g.MapGet("/reservations", async (VerpPracticesService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListReservationsAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListMaterialReservations");
        g.MapPost("/reservations", async (HttpContext http, VerpPracticesService h, CreateReservationRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateReservationAsync(b.ReservationNo, b.SourceKind, b.SourceRefNo, b.WarehouseCode, b.ItemCode, b.PriorityLevel, b.RequestedQty, b.AvailableQty, b.DeliveryDueDate, b.ExpiresAt, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateMaterialReservation").RequireIdempotency("inv.reservation.create").WithEntityVersion();
        g.MapPost("/reservations/{id:guid}/release", async (HttpContext http, VerpPracticesService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ReleaseReservationAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ReleaseMaterialReservation").RequireIdempotency("inv.reservation.release").WithEntityVersion(true);

        g.MapGet("/substitutes", async (VerpPracticesService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListSubstitutesAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListProductSubstitutes");
        g.MapPost("/substitutes", async (HttpContext http, VerpPracticesService h, AddSubstituteRequest b, CancellationToken ct) =>
        {
            var r = await h.AddSubstituteAsync(b.PrimaryItemCode, b.SubstituteItemCode, b.ConversionRate, b.PriorityOrder, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("AddProductSubstitute").RequireIdempotency("inv.substitute.create").WithEntityVersion();

        g.MapGet("/material-snapshots", async (VerpPracticesService h, string? productionOrderNo, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListSnapshotsAsync(productionOrderNo, PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListMaterialSnapshots");
        g.MapPost("/material-snapshots", async (HttpContext http, VerpPracticesService h, ComputeSnapshotRequest b, CancellationToken ct) =>
        {
            var r = await h.ComputeMaterialSnapshotAsync(b.ProductionOrderNo, b.ItemCode, b.PlannedQty, b.IssuedQty, b.ReturnedQty, b.WipTransferExcludedQty, b.ActualMaterialCost, b.FallbackReceiptUnitCost, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("ComputeMaterialSnapshot").RequireIdempotency("mfg.material_snapshot.compute").WithEntityVersion();

        g.MapGet("/qc-batches", async (VerpPracticesService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListQcBatchesAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListQcBatches");
        g.MapPost("/qc-batches", async (HttpContext http, VerpPracticesService h, RecordQcBatchRequest b, CancellationToken ct) =>
        {
            var r = await h.RecordQcBatchAsync(b.BatchNo, b.FlowType, b.EntryMode, b.ItemCode, b.LotNo, b.AqlLevel, b.InspectedQty, b.Criteria, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RecordQcBatch").RequireIdempotency("qms.batch.create").WithEntityVersion();
        g.MapPost("/qc-batches/{id:guid}/approve", async (HttpContext http, VerpPracticesService h, Guid id, ApproveQcBatchRequest b, CancellationToken ct) =>
        {
            var r = await h.ApproveQcBatchDispositionAsync(id, http.Request.RequireIfMatch(), b.Disposition, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveQcBatchDisposition").RequireIdempotency("qms.batch.approve").WithEntityVersion(true);

        g.MapGet("/order-progress", async (VerpPracticesService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListOrderProgressAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListOrderProgress");
        g.MapPost("/order-progress", async (HttpContext http, VerpPracticesService h, UpsertOrderProgressRequest b, CancellationToken ct) =>
        {
            var r = await h.UpsertOrderProgressAsync(b.OrderNo, b.LineNo, b.ItemCode, b.PriorityLevel, b.OrderedQty, b.ReservedQty, b.DeliveredQty, b.InvoicedQty, b.DeliveryDueDate, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("UpsertOrderProgress").RequireIdempotency("sal.order_progress.upsert").WithEntityVersion();

        return company;
    }
}
