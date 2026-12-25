using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.SupplyManufacturing.Application;
using Erp.Core.Modules.SupplyManufacturing.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.SupplyManufacturing;

public sealed class SupplyManufacturingStore(ErpDbContext db, IExecutionScopeAccessor scopes) : ISupplyManufacturingStore
{
    public async Task<IReadOnlyList<BinLocationDto>> ListBinsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,warehouse_id,zone_code,bin_code,max_weight_kg,used_weight_kg,hazard_class,is_active,row_version FROM wms.bin_location WHERE tenant_id=@tenant AND company_id=@company ORDER BY bin_code LIMIT @lim",
            ReadBin, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<BinLocationDto?> GetBinAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,warehouse_id,zone_code,bin_code,max_weight_kg,used_weight_kg,hazard_class,is_active,row_version FROM wms.bin_location WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadBin, ct, C(new SqlParam("id", id)));
    public Task InsertBinAsync(BinLocationDto d, decimal maxKg, decimal usedKg, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO wms.bin_location (tenant_id,company_id,id,warehouse_id,zone_code,bin_code,max_weight_kg,used_weight_kg,hazard_class,is_active) VALUES (@tenant,@company,@id,@wh,@zc,@bc,@mx,@us,@hc,@ac)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("wh", d.WarehouseId), new SqlParam("zc", d.ZoneCode), new SqlParam("bc", d.BinCode), new SqlParam("mx", maxKg, NpgsqlDbType.Numeric), new SqlParam("us", usedKg, NpgsqlDbType.Numeric), new SqlParam("hc", d.HazardClass), new SqlParam("ac", d.IsActive)));
    public async Task UpdateBinWeightAsync(Guid id, decimal usedKg, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE wms.bin_location SET used_weight_kg=@us,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("us", usedKg, NpgsqlDbType.Numeric))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<WarehouseTaskDto>> ListTasksAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,task_kind,task_no,warehouse_id,item_id,lot_no,picking_policy,planned_qty,actual_qty,sscc_code,status,assigned_to,approved_by,row_version FROM wms.warehouse_task WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadTask, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<WarehouseTaskDto?> GetTaskAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,task_kind,task_no,warehouse_id,item_id,lot_no,picking_policy,planned_qty,actual_qty,sscc_code,status,assigned_to,approved_by,row_version FROM wms.warehouse_task WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadTask, ct, C(new SqlParam("id", id)));
    public Task InsertTaskAsync(WarehouseTaskDto d, decimal planned, decimal actual, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO wms.warehouse_task (tenant_id,company_id,id,task_kind,task_no,warehouse_id,item_id,lot_no,picking_policy,planned_qty,actual_qty,sscc_code,status,assigned_to) VALUES (@tenant,@company,@id,@tk,@tn,@wh,@it,@ln,@pp,@pq,@aq,@sc,@st,@at)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("tk", d.TaskKind), new SqlParam("tn", d.TaskNo), new SqlParam("wh", d.WarehouseId), new SqlParam("it", d.ItemId), SqlParam.Text("ln", d.LotNo), new SqlParam("pp", d.PickingPolicy), new SqlParam("pq", planned, NpgsqlDbType.Numeric), new SqlParam("aq", actual, NpgsqlDbType.Numeric), SqlParam.Text("sc", d.SsccCode), new SqlParam("st", d.Status), new SqlParam("at", d.AssignedTo)));
    public async Task UpdateTaskAsync(WarehouseTaskDto d, decimal actual, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE wms.warehouse_task SET actual_qty=@aq,status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("aq", actual, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ShipmentDto>> ListShipmentsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,shipment_no,direction,carrier_code,quoted_freight,actual_freight,currency_code,status,status_seq,pod_reference,row_version FROM scm.shipment WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadShipment, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<ShipmentDto?> GetShipmentAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,shipment_no,direction,carrier_code,quoted_freight,actual_freight,currency_code,status,status_seq,pod_reference,row_version FROM scm.shipment WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadShipment, ct, C(new SqlParam("id", id)));
    public Task InsertShipmentAsync(ShipmentDto d, decimal quoted, decimal actual, Guid createdBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO scm.shipment (tenant_id,company_id,id,shipment_no,direction,carrier_code,quoted_freight,actual_freight,currency_code,status,status_seq,pod_reference,created_by) VALUES (@tenant,@company,@id,@sn,@dir,@cc,@qf,@af,@cur,@st,@sq,@pod,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sn", d.ShipmentNo), new SqlParam("dir", d.Direction), new SqlParam("cc", d.CarrierCode), new SqlParam("qf", quoted, NpgsqlDbType.Numeric), new SqlParam("af", actual, NpgsqlDbType.Numeric), new SqlParam("cur", d.CurrencyCode), new SqlParam("st", d.Status), new SqlParam("sq", d.StatusSeq), SqlParam.Text("pod", d.PodReference), new SqlParam("by", createdBy)));
    public async Task UpdateShipmentAsync(ShipmentDto d, decimal actual, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE scm.shipment SET actual_freight=@af,status=@st,status_seq=@sq,pod_reference=@pod,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("af", actual, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("sq", d.StatusSeq), SqlParam.Text("pod", d.PodReference))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<MrpProposalDto>> ListMrpProposalsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,proposal_no,proposal_kind,item_id,site_id,demand_source,gross_qty,net_qty,due_date,pegging_ref,status,created_by,approved_by,row_version FROM planning.mrp_proposal WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadMrp, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<MrpProposalDto?> GetMrpProposalAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,proposal_no,proposal_kind,item_id,site_id,demand_source,gross_qty,net_qty,due_date,pegging_ref,status,created_by,approved_by,row_version FROM planning.mrp_proposal WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadMrp, ct, C(new SqlParam("id", id)));
    public Task InsertMrpProposalAsync(MrpProposalDto d, decimal gross, decimal net, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO planning.mrp_proposal (tenant_id,company_id,id,proposal_no,proposal_kind,item_id,site_id,demand_source,gross_qty,net_qty,due_date,pegging_ref,status,created_by) VALUES (@tenant,@company,@id,@pn,@pk,@it,@si,@ds,@gq,@nq,@dd,@pr,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("pn", d.ProposalNo), new SqlParam("pk", d.ProposalKind), new SqlParam("it", d.ItemId), new SqlParam("si", d.SiteId), new SqlParam("ds", d.DemandSource), new SqlParam("gq", gross, NpgsqlDbType.Numeric), new SqlParam("nq", net, NpgsqlDbType.Numeric), new SqlParam("dd", d.DueDate, NpgsqlDbType.Date), new SqlParam("pr", d.PeggingRef), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateMrpProposalAsync(MrpProposalDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE planning.mrp_proposal SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ProductionOrderDto>> ListProductionOrdersAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,order_no,item_id,bom_version_id,routing_version_id,is_subcontract,planned_qty,completed_qty,scrap_qty,wip_cost,status,created_by,released_by,row_version FROM mfg.production_order WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadPo, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<ProductionOrderDto?> GetProductionOrderAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,order_no,item_id,bom_version_id,routing_version_id,is_subcontract,planned_qty,completed_qty,scrap_qty,wip_cost,status,created_by,released_by,row_version FROM mfg.production_order WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadPo, ct, C(new SqlParam("id", id)));
    public Task InsertProductionOrderAsync(ProductionOrderDto d, decimal planned, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.production_order (tenant_id,company_id,id,order_no,item_id,bom_version_id,routing_version_id,is_subcontract,planned_qty,status,created_by) VALUES (@tenant,@company,@id,@on,@it,@bv,@rv,@sub,@pq,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("on", d.OrderNo), new SqlParam("it", d.ItemId), new SqlParam("bv", d.BomVersionId), SqlParam.Uuid("rv", d.RoutingVersionId), new SqlParam("sub", d.IsSubcontract), new SqlParam("pq", planned, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateProductionOrderAsync(ProductionOrderDto d, decimal completed, decimal scrap, decimal wip, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE mfg.production_order SET completed_qty=@cq,scrap_qty=@sq,wip_cost=@wc,status=@st,released_by=@rb,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("cq", completed, NpgsqlDbType.Numeric), new SqlParam("sq", scrap, NpgsqlDbType.Numeric), new SqlParam("wc", wip, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), SqlParam.Uuid("rb", d.ReleasedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<InspectionRecordDto>> ListInspectionsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,inspection_no,stage,spec_version,item_id,lot_no,measured_value,min_spec,max_spec,disposition,inspected_by,approved_by,row_version FROM qms.inspection_record WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadInsp, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<InspectionRecordDto?> GetInspectionAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,inspection_no,stage,spec_version,item_id,lot_no,measured_value,min_spec,max_spec,disposition,inspected_by,approved_by,row_version FROM qms.inspection_record WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadInsp, ct, C(new SqlParam("id", id)));
    public Task InsertInspectionAsync(InspectionRecordDto d, decimal measured, decimal minSpec, decimal maxSpec, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO qms.inspection_record (tenant_id,company_id,id,inspection_no,stage,spec_version,item_id,lot_no,measured_value,min_spec,max_spec,disposition,inspected_by) VALUES (@tenant,@company,@id,@in,@st,@sv,@it,@ln,@mv,@mn,@mx,@dp,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("in", d.InspectionNo), new SqlParam("st", d.Stage), new SqlParam("sv", d.SpecVersion), new SqlParam("it", d.ItemId), new SqlParam("ln", d.LotNo), new SqlParam("mv", measured, NpgsqlDbType.Numeric), new SqlParam("mn", minSpec, NpgsqlDbType.Numeric), new SqlParam("mx", maxSpec, NpgsqlDbType.Numeric), new SqlParam("dp", d.Disposition), new SqlParam("by", d.InspectedBy)));
    public async Task UpdateInspectionAsync(InspectionRecordDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE qms.inspection_record SET disposition=@dp,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("dp", d.Disposition), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<MaintenanceWorkOrderDto>> ListWorkOrdersAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,work_order_no,equipment_id,trigger_kind,failure_code,spare_cost,labor_cost,downtime_minutes,status,row_version FROM mnt.work_order WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            r => new MaintenanceWorkOrderDto(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetInt32(7), r.GetString(8), r.GetInt64(9)), ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertWorkOrderAsync(MaintenanceWorkOrderDto d, decimal spare, decimal labor, Guid createdBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mnt.work_order (tenant_id,company_id,id,work_order_no,equipment_id,trigger_kind,failure_code,spare_cost,labor_cost,downtime_minutes,status,created_by) VALUES (@tenant,@company,@id,@wn,@eq,@tk,@fc,@sc,@lc,@dm,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("wn", d.WorkOrderNo), new SqlParam("eq", d.EquipmentId), new SqlParam("tk", d.TriggerKind), SqlParam.Text("fc", d.FailureCode), new SqlParam("sc", spare, NpgsqlDbType.Numeric), new SqlParam("lc", labor, NpgsqlDbType.Numeric), new SqlParam("dm", d.DowntimeMinutes), new SqlParam("st", d.Status), new SqlParam("by", createdBy)));

    private static BinLocationDto ReadBin(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetBoolean(7), r.GetInt64(8));
    private static WarehouseTaskDto ReadTask(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetGuid(3), r.GetGuid(4), r.IsDBNull(5) ? null : r.GetString(5), r.GetString(6), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.IsDBNull(9) ? null : r.GetString(9), r.GetString(10), r.GetGuid(11), r.IsDBNull(12) ? null : r.GetGuid(12), r.GetInt64(13));
    private static ShipmentDto ReadShipment(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetString(7), r.GetInt32(8), r.IsDBNull(9) ? null : r.GetString(9), r.GetInt64(10));
    private static MrpProposalDto ReadMrp(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetGuid(3), r.GetGuid(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DateOnly.FromDateTime(r.GetDateTime(8)), r.GetString(9), r.GetString(10), r.GetGuid(11), r.IsDBNull(12) ? null : r.GetGuid(12), r.GetInt64(13));
    private static ProductionOrderDto ReadPo(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), r.IsDBNull(4) ? null : r.GetGuid(4), r.GetBoolean(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), r.GetString(10), r.GetGuid(11), r.IsDBNull(12) ? null : r.GetGuid(12), r.GetInt64(13));
    private static InspectionRecordDto ReadInsp(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetGuid(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.GetGuid(10), r.IsDBNull(11) ? null : r.GetGuid(11), r.GetInt64(12));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
}

public static class SupplyManufacturingInfrastructureModule
{
    public static IServiceCollection AddSupplyManufacturingModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, SupplyMfgPermissionModule>();
        services.AddScoped<ISupplyManufacturingStore, SupplyManufacturingStore>();
        services.AddScoped<SupplyManufacturingService>();
        return services;
    }
}
