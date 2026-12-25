using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.SupplyManufacturing.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.SupplyManufacturing.Application;

public interface ISupplyManufacturingStore
{
    Task<IReadOnlyList<BinLocationDto>> ListBinsAsync(int limit, CancellationToken ct);
    Task<BinLocationDto?> GetBinAsync(Guid id, CancellationToken ct);
    Task InsertBinAsync(BinLocationDto dto, decimal maxKg, decimal usedKg, CancellationToken ct);
    Task UpdateBinWeightAsync(Guid id, decimal usedKg, long version, CancellationToken ct);
    Task<IReadOnlyList<WarehouseTaskDto>> ListTasksAsync(int limit, CancellationToken ct);
    Task<WarehouseTaskDto?> GetTaskAsync(Guid id, CancellationToken ct);
    Task InsertTaskAsync(WarehouseTaskDto dto, decimal planned, decimal actual, CancellationToken ct);
    Task UpdateTaskAsync(WarehouseTaskDto dto, decimal actual, CancellationToken ct);
    Task<IReadOnlyList<ShipmentDto>> ListShipmentsAsync(int limit, CancellationToken ct);
    Task<ShipmentDto?> GetShipmentAsync(Guid id, CancellationToken ct);
    Task InsertShipmentAsync(ShipmentDto dto, decimal quoted, decimal actual, Guid createdBy, CancellationToken ct);
    Task UpdateShipmentAsync(ShipmentDto dto, decimal actual, CancellationToken ct);
    Task<IReadOnlyList<MrpProposalDto>> ListMrpProposalsAsync(int limit, CancellationToken ct);
    Task<MrpProposalDto?> GetMrpProposalAsync(Guid id, CancellationToken ct);
    Task InsertMrpProposalAsync(MrpProposalDto dto, decimal gross, decimal net, CancellationToken ct);
    Task UpdateMrpProposalAsync(MrpProposalDto dto, CancellationToken ct);
    Task<IReadOnlyList<ProductionOrderDto>> ListProductionOrdersAsync(int limit, CancellationToken ct);
    Task<ProductionOrderDto?> GetProductionOrderAsync(Guid id, CancellationToken ct);
    Task InsertProductionOrderAsync(ProductionOrderDto dto, decimal planned, CancellationToken ct);
    Task UpdateProductionOrderAsync(ProductionOrderDto dto, decimal completed, decimal scrap, decimal wip, CancellationToken ct);
    Task<IReadOnlyList<InspectionRecordDto>> ListInspectionsAsync(int limit, CancellationToken ct);
    Task<InspectionRecordDto?> GetInspectionAsync(Guid id, CancellationToken ct);
    Task InsertInspectionAsync(InspectionRecordDto dto, decimal measured, decimal minSpec, decimal maxSpec, CancellationToken ct);
    Task UpdateInspectionAsync(InspectionRecordDto dto, CancellationToken ct);
    Task<IReadOnlyList<MaintenanceWorkOrderDto>> ListWorkOrdersAsync(int limit, CancellationToken ct);
    Task InsertWorkOrderAsync(MaintenanceWorkOrderDto dto, decimal spare, decimal labor, Guid createdBy, CancellationToken ct);
}

[Capability("WMS-01"), Capability("WMS-02"), Capability("WMS-03"), Capability("WMS-04"), Capability("WMS-05"), Capability("WMS-06")]
[Capability("SCM-01"), Capability("SCM-02"), Capability("SCM-03"), Capability("SCM-04")]
[Capability("PLN-01"), Capability("PLN-02"), Capability("PLN-03"), Capability("PLN-04"), Capability("PLN-05")]
[Capability("MFG-01"), Capability("MFG-02"), Capability("MFG-03"), Capability("MFG-04"), Capability("MFG-05"), Capability("MFG-06"), Capability("MFG-07")]
[Capability("QMS-01"), Capability("QMS-02"), Capability("QMS-03"), Capability("QMS-04")]
[Capability("MNT-01"), Capability("MNT-02"), Capability("MNT-03"), Capability("MNT-04"), Capability("MNT-05")]
public sealed class SupplyManufacturingService(
    ITransactionRunner transactions, ISupplyManufacturingStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<BinLocationDto>> ListBinsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(SupplyMfgPermissions.WmsManage, ct).ConfigureAwait(false); return await store.ListBinsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<BinLocationDto> CreateBinAsync(Guid warehouseId, string zoneCode, string binCode, string maxWeightKg, string hazardClass, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.WmsManage, ct).ConfigureAwait(false);
            var maxKg = Pos(maxWeightKg, "maxWeightKg");
            var dto = new BinLocationDto(ids.NewId(), warehouseId, Text(zoneCode, "zoneCode", 32), Text(binCode, "binCode", 64), DecimalText.Format(maxKg), "0", Text(hazardClass, "hazardClass", 32), true, 1);
            await store.InsertBinAsync(dto, maxKg, 0m, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "wms.bin", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<BinLocationDto> PutawayToBinAsync(Guid binId, long expectedVersion, string addWeightKg, string itemHazardClass, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.WmsManage, ct).ConfigureAwait(false);
            var bin = await store.GetBinAsync(binId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("bin"));
            if (bin.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (!string.Equals(bin.HazardClass, itemHazardClass, StringComparison.OrdinalIgnoreCase))
                throw new ErpException(new ErpError("wms.bin.incompatible_hazard", ErrorKind.Conflict, "WMS-01 blocks putaway of incompatible hazard class."));
            var nextWeight = NonNeg(bin.UsedWeightKg, "usedWeightKg") + Pos(addWeightKg, "addWeightKg");
            if (nextWeight > Pos(bin.MaxWeightKg, "maxWeightKg"))
                throw new ErpException(new ErpError("wms.bin.capacity_exceeded", ErrorKind.Conflict, "WMS-01 bin weight capacity exceeded."));
            await store.UpdateBinWeightAsync(binId, nextWeight, expectedVersion, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "wms.bin", binId, expectedVersion + 1, null, null, null, null), ct).ConfigureAwait(false);
            return bin with { UsedWeightKg = DecimalText.Format(nextWeight), Version = expectedVersion + 1 };
        }, ct0);

    public Task<WarehouseTaskDto> CreateTaskAsync(string taskKind, string taskNo, Guid warehouseId, Guid itemId, string? lotNo, string pickingPolicy, string plannedQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.WmsManage, ct).ConfigureAwait(false);
            if (taskKind is not ("putaway" or "wave_pick" or "pack_sscc" or "cycle_count")) throw Invalid("taskKind", "Invalid kind.");
            if (pickingPolicy is not ("FEFO" or "FIFO" or "NONE")) throw Invalid("pickingPolicy", "FEFO|FIFO|NONE.");
            var planned = NonNeg(plannedQty, "plannedQty");
            var dto = new WarehouseTaskDto(ids.NewId(), taskKind, Text(taskNo, "taskNo", 64), warehouseId, itemId, lotNo?.Trim(), pickingPolicy, DecimalText.Format(planned), "0", null, "open", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertTaskAsync(dto, planned, 0m, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "wms.task", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<WarehouseTaskDto> ApproveCycleCountVarianceAsync(Guid taskId, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.WmsCountApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetTaskAsync(taskId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("warehouse task"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.AssignedTo == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "WMS-06 counter cannot self-approve variance."));
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdateTaskAsync(next, NonNeg(cur.ActualQty, "actualQty"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "wms.task", taskId, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<IReadOnlyList<ShipmentDto>> ListShipmentsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(SupplyMfgPermissions.ScmManage, ct).ConfigureAwait(false); return await store.ListShipmentsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<ShipmentDto> CreateShipmentAsync(string shipmentNo, string direction, string carrierCode, string quotedFreight, string currencyCode, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.ScmManage, ct).ConfigureAwait(false);
            if (direction is not ("outbound" or "reverse_rma")) throw Invalid("direction", "outbound|reverse_rma.");
            var qf = NonNeg(quotedFreight, "quotedFreight");
            var dto = new ShipmentDto(ids.NewId(), Text(shipmentNo, "shipmentNo", 64), direction, Text(carrierCode, "carrierCode", 64), DecimalText.Format(qf), "0", Currency(currencyCode), "planned", 1, null, 1);
            await store.InsertShipmentAsync(dto, qf, 0m, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "scm.shipment", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<ShipmentDto> UpdateShipmentTrackingAsync(Guid id, long expectedVersion, string status, int statusSeq, string actualFreight, string? podReference, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.ScmManage, ct).ConfigureAwait(false);
            var cur = await store.GetShipmentAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("shipment"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (statusSeq <= cur.StatusSeq) throw new ErpException(new ErpError("scm.tracking.stale_callback", ErrorKind.Conflict, "SCM-03 rejects stale out-of-order tracking callback."));
            var af = NonNeg(actualFreight, "actualFreight");
            var next = cur with { Status = status, StatusSeq = statusSeq, ActualFreight = DecimalText.Format(af), PodReference = podReference?.Trim() };
            await store.UpdateShipmentAsync(next, af, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "scm.shipment", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<MrpProposalDto> CreateMrpProposalAsync(string proposalNo, string proposalKind, Guid itemId, Guid siteId, string demandSource, string grossQty, string netQty, DateOnly dueDate, string peggingRef, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.PlnManage, ct).ConfigureAwait(false);
            if (proposalKind is not ("purchase" or "production" or "transfer")) throw Invalid("proposalKind", "Invalid kind.");
            var g = NonNeg(grossQty, "grossQty");
            var n = NonNeg(netQty, "netQty");
            var dto = new MrpProposalDto(ids.NewId(), Text(proposalNo, "proposalNo", 64), proposalKind, itemId, siteId, Text(demandSource, "demandSource", 32), DecimalText.Format(g), DecimalText.Format(n), dueDate, Text(peggingRef, "peggingRef", 128), "proposed", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertMrpProposalAsync(dto, g, n, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "pln.mrp_proposal", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<ProductionOrderDto>> ListProductionOrdersAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(SupplyMfgPermissions.MfgManage, ct).ConfigureAwait(false); return await store.ListProductionOrdersAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<ProductionOrderDto> CreateProductionOrderAsync(string orderNo, Guid itemId, Guid bomVersionId, Guid? routingVersionId, bool isSubcontract, string plannedQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.MfgManage, ct).ConfigureAwait(false);
            var pq = Pos(plannedQty, "plannedQty");
            var dto = new ProductionOrderDto(ids.NewId(), Text(orderNo, "orderNo", 64), itemId, bomVersionId, routingVersionId, isSubcontract, DecimalText.Format(pq), "0", "0", "0", "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertProductionOrderAsync(dto, pq, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mfg.production_order", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<ProductionOrderDto> ReleaseProductionOrderAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.MfgRelease, ct).ConfigureAwait(false);
            var cur = await store.GetProductionOrderAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("production order"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            var next = cur with { Status = "released", ReleasedBy = scopes.Current.RequiredUser.Value };
            await store.UpdateProductionOrderAsync(next, 0m, 0m, 0m, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mfg.production_order.released", "mfg.production_order", id, "MFG-03", cur.OrderNo), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "mfg.production_order", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<InspectionRecordDto> RecordInspectionAsync(string inspectionNo, string stage, string specVersion, Guid itemId, string lotNo, string measuredValue, string minSpec, string maxSpec, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.QmsInspect, ct).ConfigureAwait(false);
            var m = Dec(measuredValue, "measuredValue");
            var min = Dec(minSpec, "minSpec");
            var max = Dec(maxSpec, "maxSpec");
            if (max < min) throw Invalid("maxSpec", ">= minSpec.");
            var disposition = m >= min && m <= max ? "released" : "quarantine";
            var dto = new InspectionRecordDto(ids.NewId(), Text(inspectionNo, "inspectionNo", 64), Text(stage, "stage", 32), Text(specVersion, "specVersion", 64), itemId, Text(lotNo, "lotNo", 64), DecimalText.Format(m), DecimalText.Format(min), DecimalText.Format(max), disposition, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertInspectionAsync(dto, m, min, max, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "qms.inspection", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<InspectionRecordDto> DispositionInspectionAsync(Guid id, long expectedVersion, string disposition, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.QmsRelease, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetInspectionAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("inspection"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.InspectedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "QMS-03 inspector cannot self-approve quarantine release."));
            var next = cur with { Disposition = disposition, ApprovedBy = actor };
            await store.UpdateInspectionAsync(next, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "qms.inspection", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<MaintenanceWorkOrderDto> CreateMaintenanceWorkOrderAsync(string workOrderNo, Guid equipmentId, string triggerKind, string? failureCode, string spareCost, string laborCost, int downtimeMinutes, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(SupplyMfgPermissions.MntManage, ct).ConfigureAwait(false);
            var spare = NonNeg(spareCost, "spareCost");
            var labor = NonNeg(laborCost, "laborCost");
            if (downtimeMinutes < 0) throw Invalid("downtimeMinutes", ">= 0.");
            var dto = new MaintenanceWorkOrderDto(ids.NewId(), Text(workOrderNo, "workOrderNo", 64), equipmentId, Text(triggerKind, "triggerKind", 32), failureCode?.Trim(), DecimalText.Format(spare), DecimalText.Format(labor), downtimeMinutes, "open", 1);
            await store.InsertWorkOrderAsync(dto, spare, labor, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mnt.work_order", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("mfg.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static string Currency(string? v) => v is not null && v.Trim().Length == 3 ? v.Trim().ToUpperInvariant() : throw Invalid("currencyCode", "ISO 3.");
    private static decimal Pos(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d > 0m ? d : throw Invalid(f, "> 0.");
    private static decimal NonNeg(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d >= 0m ? d : throw Invalid(f, ">= 0.");
    private static decimal Dec(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) ? d : throw Invalid(f, "Invalid decimal.");
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "mfg.input.invalid", m));
}
