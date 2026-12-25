using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Paging;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpPractices.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.VerpPractices.Application;

public interface IVerpPracticesStore
{
    Task<PagedResult<MaterialReservationDto>> ListReservationsAsync(PageRequest page, CancellationToken ct);
    Task<MaterialReservationDto?> GetReservationAsync(Guid id, CancellationToken ct);
    Task InsertReservationAsync(MaterialReservationDto dto, decimal req, decimal res, decimal cons, decimal sh, CancellationToken ct);
    Task UpdateReservationAsync(MaterialReservationDto dto, decimal res, decimal cons, decimal sh, CancellationToken ct);

    Task<PagedResult<ProductSubstituteDto>> ListSubstitutesAsync(PageRequest page, CancellationToken ct);
    Task InsertSubstituteAsync(ProductSubstituteDto dto, decimal rate, Guid createdBy, CancellationToken ct);

    Task<PagedResult<ProductionMaterialSnapshotDto>> ListSnapshotsAsync(string? productionOrderNo, PageRequest page, CancellationToken ct);
    Task<int> GetLatestSnapshotGenerationAsync(string productionOrderNo, string itemCode, CancellationToken ct);
    Task MarkPriorSnapshotsStaleAsync(string productionOrderNo, string itemCode, CancellationToken ct);
    Task InsertSnapshotAsync(ProductionMaterialSnapshotDto dto, decimal planned, decimal issued, decimal returned, decimal wipExcl, decimal net, decimal cost, decimal unitCost, Guid createdBy, CancellationToken ct);

    Task<PagedResult<QcInspectionBatchDto>> ListQcBatchesAsync(PageRequest page, CancellationToken ct);
    Task<QcInspectionBatchDto?> GetQcBatchAsync(Guid id, CancellationToken ct);
    Task InsertQcBatchAsync(QcInspectionBatchDto dto, decimal inspected, decimal passed, decimal nonconf, CancellationToken ct);
    Task UpdateQcBatchAsync(QcInspectionBatchDto dto, CancellationToken ct);

    Task<PagedResult<OrderPriorityProgressDto>> ListOrderProgressAsync(PageRequest page, CancellationToken ct);
    Task<OrderPriorityProgressDto?> GetOrderProgressAsync(Guid id, CancellationToken ct);
    Task InsertOrderProgressAsync(OrderPriorityProgressDto dto, decimal ord, decimal res, decimal del, decimal inv, Guid createdBy, CancellationToken ct);
    Task UpdateOrderProgressAsync(OrderPriorityProgressDto dto, decimal res, decimal del, decimal inv, CancellationToken ct);
}

/// <summary>Thuần toán học nghiệp vụ trích từ baseline VErp (BP-01, BP-03, BP-10, BP-11).</summary>
public static class VerpBusinessMath
{
    public static (decimal Reserved, decimal Shortage, string Status) ComputeReservationAllocation(decimal requestedQty, decimal availableQty)
    {
        var cap = Math.Max(0m, availableQty);
        var reserved = Math.Min(requestedQty, cap);
        var shortage = requestedQty - reserved;
        var status = shortage == 0m ? "active" : "partial";
        return (reserved, shortage, status);
    }

    public static decimal ComputeSubstituteQty(decimal primaryQty, decimal conversionRate)
        => RoundingPolicy.Default.Round(RoundingPolicy.Multiply(primaryQty, conversionRate, "substituteQty"), 8);

    public static (decimal NetConsumed, decimal UnitCost) ComputeNetMaterialCost(decimal issuedQty, decimal returnedQty, decimal actualMaterialCost, decimal fallbackReceiptUnitCost)
    {
        // BP-10: trừ nhập trả kho; không trừ luân chuyển WIP nội bộ.
        var net = issuedQty - returnedQty;
        var unitCost = net > 0m ? RoundingPolicy.Default.Round(RoundingPolicy.Divide(actualMaterialCost, net, "unitCost"), 8) : Math.Max(0m, fallbackReceiptUnitCost);
        return (net, unitCost);
    }

    public static (decimal PassedQty, decimal BatchNonconformingQty, string DefaultDisposition) AggregateQcCriteria(
        decimal inspectedQty, IReadOnlyList<(decimal Passed, decimal Failed)> criteria)
    {
        // VErp QC bottleneck rule: Passed = MIN(criteria.Passed), Nonconforming = MAX(criteria.Failed), distinct units only.
        if (criteria.Count == 0)
        {
            return (inspectedQty, 0m, "released");
        }
        var minPassed = criteria.Min(c => c.Passed);
        var maxFailed = criteria.Max(c => c.Failed);
        if (minPassed < 0m || maxFailed < 0m || minPassed + maxFailed > inspectedQty)
        {
            throw new ErpException(new ErpError("qms.batch.quantity_exceeds_inspected", ErrorKind.Validation,
                "Tổng số lượng đạt và không đạt vượt quá số lượng kiểm tra (inspected_qty)."));
        }
        var disposition = maxFailed > 0m ? "quarantine" : "released";
        return (minPassed, maxFailed, disposition);
    }

    public static string ComputeFulfillmentStatus(decimal orderedQty, decimal deliveredQty)
        => deliveredQty <= 0m ? "none" : deliveredQty >= orderedQty ? "full" : "partial";
}

[Capability("INV-02"), Capability("INV-03"), Capability("SAL-02"), Capability("SAL-05"), Capability("PUR-04")]
[Capability("MFG-01"), Capability("MFG-04"), Capability("MFG-06"), Capability("CST-04")]
[Capability("QMS-01"), Capability("QMS-02"), Capability("QMS-03")]
public sealed class VerpPracticesService(
    ITransactionRunner transactions, IVerpPracticesStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IClock clock, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<PagedResult<MaterialReservationDto>> ListReservationsAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpPracticesPermissions.ReservationManage, ct).ConfigureAwait(false); return await store.ListReservationsAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<MaterialReservationDto> CreateReservationAsync(
        string reservationNo, string sourceKind, string sourceRefNo, string warehouseCode, string itemCode,
        int priorityLevel, string requestedQty, string availableQty, DateOnly? deliveryDueDate, DateTimeOffset? expiresAt, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpPracticesPermissions.ReservationManage, ct).ConfigureAwait(false);
            if (sourceKind is not ("sales_order" or "production_order")) throw Invalid("sourceKind", "sales_order|production_order.");
            if (priorityLevel is < 1 or > 3) throw Invalid("priorityLevel", "1=Normal, 2=Priority, 3=Urgent.");
            var req = Pos(requestedQty, "requestedQty");
            var avail = NonNeg(availableQty, "availableQty");
            var (res, shortage, status) = VerpBusinessMath.ComputeReservationAllocation(req, avail);
            var dto = new MaterialReservationDto(
                ids.NewId(), Text(reservationNo, "reservationNo", 64), sourceKind, Text(sourceRefNo, "sourceRefNo", 64),
                Text(warehouseCode, "warehouseCode", 64), Text(itemCode, "itemCode", 64), priorityLevel,
                DecimalText.Format(req), DecimalText.Format(res), "0", DecimalText.Format(shortage),
                deliveryDueDate, expiresAt, status, scopes.Current.RequiredUser.Value, 1);
            await store.InsertReservationAsync(dto, req, res, 0m, shortage, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("inv.reservation.created", "inv.reservation", dto.Id, "INV-02", dto.ReservationNo), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.reservation", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<MaterialReservationDto> ReleaseReservationAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpPracticesPermissions.ReservationManage, ct).ConfigureAwait(false);
            var cur = await store.GetReservationAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("material reservation"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status is "released" or "fulfilled") throw new ErpException(new ErpError("inv.reservation.already_closed", ErrorKind.Conflict, "Reservation is already released or fulfilled."));
            var consumed = NonNeg(cur.ConsumedQty, "consumedQty");
            var req = Pos(cur.RequestedQty, "requestedQty");
            var nextShortage = req - consumed;
            var next = cur with { ReservedQty = DecimalText.Format(consumed), ShortageQty = DecimalText.Format(nextShortage), Status = "released" };
            await store.UpdateReservationAsync(next, consumed, consumed, nextShortage, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("inv.reservation.released", "inv.reservation", id, "INV-02", cur.ReservationNo), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "inv.reservation", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<PagedResult<ProductSubstituteDto>> ListSubstitutesAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpPracticesPermissions.SubstituteManage, ct).ConfigureAwait(false); return await store.ListSubstitutesAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<ProductSubstituteDto> AddSubstituteAsync(string primaryItemCode, string substituteItemCode, string conversionRate, int priorityOrder, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpPracticesPermissions.SubstituteManage, ct).ConfigureAwait(false);
            var p = Text(primaryItemCode, "primaryItemCode", 64);
            var s = Text(substituteItemCode, "substituteItemCode", 64);
            if (string.Equals(p, s, StringComparison.OrdinalIgnoreCase))
                throw new ErpException(new ErpError("inv.substitute.self_reference", ErrorKind.Validation, "Primary item cannot substitute itself."));
            var rate = Pos(conversionRate, "conversionRate");
            if (priorityOrder < 1) throw Invalid("priorityOrder", ">= 1.");
            var dto = new ProductSubstituteDto(ids.NewId(), p, s, DecimalText.Format(rate), priorityOrder, true, 1);
            await store.InsertSubstituteAsync(dto, rate, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.substitute", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<PagedResult<ProductionMaterialSnapshotDto>> ListSnapshotsAsync(string? productionOrderNo, PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpPracticesPermissions.MaterialSnapshotManage, ct).ConfigureAwait(false); return await store.ListSnapshotsAsync(productionOrderNo, page, ct).ConfigureAwait(false); }, ct0);

    public Task<ProductionMaterialSnapshotDto> ComputeMaterialSnapshotAsync(
        string productionOrderNo, string itemCode, string plannedQty, string issuedQty, string returnedQty,
        string wipTransferExcludedQty, string actualMaterialCost, string fallbackReceiptUnitCost, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpPracticesPermissions.MaterialSnapshotManage, ct).ConfigureAwait(false);
            var po = Text(productionOrderNo, "productionOrderNo", 64);
            var item = Text(itemCode, "itemCode", 64);
            var planned = NonNeg(plannedQty, "plannedQty");
            var issued = NonNeg(issuedQty, "issuedQty");
            var returned = NonNeg(returnedQty, "returnedQty");
            var wipExcl = NonNeg(wipTransferExcludedQty, "wipTransferExcludedQty");
            var cost = NonNeg(actualMaterialCost, "actualMaterialCost");
            var fallback = NonNeg(fallbackReceiptUnitCost, "fallbackReceiptUnitCost");
            var (net, unitCost) = VerpBusinessMath.ComputeNetMaterialCost(issued, returned, cost, fallback);
            var nextGen = await store.GetLatestSnapshotGenerationAsync(po, item, ct).ConfigureAwait(false) + 1;
            await store.MarkPriorSnapshotsStaleAsync(po, item, ct).ConfigureAwait(false);
            var now = clock.UtcNow;
            var dto = new ProductionMaterialSnapshotDto(
                ids.NewId(), po, item, nextGen, DecimalText.Format(planned), DecimalText.Format(issued),
                DecimalText.Format(returned), DecimalText.Format(wipExcl), DecimalText.Format(net),
                DecimalText.Format(cost), DecimalText.Format(unitCost), false, now, 1);
            await store.InsertSnapshotAsync(dto, planned, issued, returned, wipExcl, net, cost, unitCost, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mfg.material_snapshot.computed", "mfg.material_snapshot", dto.Id, "MFG-04", $"{po}/{item}#gen{nextGen}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mfg.material_snapshot", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<PagedResult<QcInspectionBatchDto>> ListQcBatchesAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpPracticesPermissions.QcBatchInspect, ct).ConfigureAwait(false); return await store.ListQcBatchesAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<QcInspectionBatchDto> RecordQcBatchAsync(
        string batchNo, string flowType, string entryMode, string itemCode, string lotNo, string aqlLevel,
        string inspectedQty, IReadOnlyList<QcCriterionInput> criteria, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpPracticesPermissions.QcBatchInspect, ct).ConfigureAwait(false);
            if (flowType is not ("purchase_order" or "production_process" or "finished_goods" or "outbound_return")) throw Invalid("flowType", "Invalid flowType.");
            if (entryMode is not ("sample_detail" or "quantity_summary")) throw Invalid("entryMode", "sample_detail|quantity_summary.");
            var insp = Pos(inspectedQty, "inspectedQty");
            var parsed = (criteria ?? []).Select(c => (NonNeg(c.PassedQty, "passedQty"), NonNeg(c.FailedQty, "failedQty"))).ToList();
            var (passed, nonconf, disposition) = VerpBusinessMath.AggregateQcCriteria(insp, parsed);
            var json = JsonSerializer.Serialize(criteria ?? []);
            var dto = new QcInspectionBatchDto(
                ids.NewId(), Text(batchNo, "batchNo", 64), flowType, entryMode, Text(itemCode, "itemCode", 64),
                Text(lotNo, "lotNo", 64), Text(aqlLevel, "aqlLevel", 16), DecimalText.Format(insp),
                DecimalText.Format(passed), DecimalText.Format(nonconf), json, disposition, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertQcBatchAsync(dto, insp, passed, nonconf, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "qms.batch", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<QcInspectionBatchDto> ApproveQcBatchDispositionAsync(Guid id, long expectedVersion, string disposition, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpPracticesPermissions.QcBatchApprove, ct).ConfigureAwait(false);
            if (disposition is not ("released" or "rework" or "scrap")) throw Invalid("disposition", "released|rework|scrap.");
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetQcBatchAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("qc inspection batch"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.InspectedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "QMS-03 inspector cannot self-approve batch disposition."));
            var next = cur with { Disposition = disposition, ApprovedBy = actor };
            await store.UpdateQcBatchAsync(next, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("qms.batch.disposition", "qms.batch", id, "QMS-03", disposition), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "qms.batch", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<PagedResult<OrderPriorityProgressDto>> ListOrderProgressAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpPracticesPermissions.OrderProgressManage, ct).ConfigureAwait(false); return await store.ListOrderProgressAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<OrderPriorityProgressDto> UpsertOrderProgressAsync(
        string orderNo, int lineNo, string itemCode, int priorityLevel, string orderedQty, string reservedQty,
        string deliveredQty, string invoicedQty, DateOnly? deliveryDueDate, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpPracticesPermissions.OrderProgressManage, ct).ConfigureAwait(false);
            if (lineNo < 1) throw Invalid("lineNo", ">= 1.");
            if (priorityLevel is < 1 or > 3) throw Invalid("priorityLevel", "1..3.");
            var ord = Pos(orderedQty, "orderedQty");
            var res = NonNeg(reservedQty, "reservedQty");
            var del = NonNeg(deliveredQty, "deliveredQty");
            var inv = NonNeg(invoicedQty, "invoicedQty");
            if (res > ord || del > ord) throw new ErpException(new ErpError("sal.progress.exceeds_ordered", ErrorKind.Validation, "BP-01 reserved/delivered qty cannot exceed ordered qty."));
            if (inv > del) throw new ErpException(new ErpError("sal.progress.invoiced_exceeds_delivered", ErrorKind.Validation, "BP-01 invoiced qty cannot exceed delivered qty under delivery invoicing policy."));
            var status = VerpBusinessMath.ComputeFulfillmentStatus(ord, del);
            var dto = new OrderPriorityProgressDto(
                ids.NewId(), Text(orderNo, "orderNo", 64), lineNo, Text(itemCode, "itemCode", 64), priorityLevel,
                DecimalText.Format(ord), DecimalText.Format(res), DecimalText.Format(del), DecimalText.Format(inv),
                status, deliveryDueDate, 1);
            await store.InsertOrderProgressAsync(dto, ord, res, del, inv, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "sal.order_progress", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("verp.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static decimal Pos(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d > 0m ? d : throw Invalid(f, "> 0.");
    private static decimal NonNeg(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d >= 0m ? d : throw Invalid(f, ">= 0.");
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "verp.input.invalid", m));
}
