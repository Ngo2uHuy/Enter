using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Paging;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.VerpPractices.Application;
using Erp.Core.Modules.VerpPractices.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.VerpPractices;

public sealed class VerpPracticesStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IVerpPracticesStore
{
    public Task<PagedResult<MaterialReservationDto>> ListReservationsAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync(
            "SELECT id,reservation_no,source_kind,source_ref_no,warehouse_code,item_code,priority_level,requested_qty,reserved_qty,consumed_qty,shortage_qty,delivery_due_date,expires_at,status,created_by,row_version,created_at FROM inventory.material_reservation WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR reservation_no ILIKE @q OR item_code ILIKE @q OR source_ref_no ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadRes(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(16), r.GetGuid(0))), page, ct, P(page));

    public Task<MaterialReservationDto?> GetReservationAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT id,reservation_no,source_kind,source_ref_no,warehouse_code,item_code,priority_level,requested_qty,reserved_qty,consumed_qty,shortage_qty,delivery_due_date,expires_at,status,created_by,row_version FROM inventory.material_reservation WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadRes, ct, C(new SqlParam("id", id)));

    public Task InsertReservationAsync(MaterialReservationDto d, decimal req, decimal res, decimal cons, decimal sh, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO inventory.material_reservation (tenant_id,company_id,id,reservation_no,source_kind,source_ref_no,warehouse_code,item_code,priority_level,requested_qty,reserved_qty,consumed_qty,shortage_qty,delivery_due_date,expires_at,status,created_by) VALUES (@tenant,@company,@id,@rn,@sk,@sr,@wc,@ic,@pl,@rq,@rs,@cs,@sh,@dd,@ex,@st,@by)",
            ct, C(
                new SqlParam("id", d.Id), new SqlParam("rn", d.ReservationNo), new SqlParam("sk", d.SourceKind),
                new SqlParam("sr", d.SourceRefNo), new SqlParam("wc", d.WarehouseCode), new SqlParam("ic", d.ItemCode),
                new SqlParam("pl", d.PriorityLevel), new SqlParam("rq", req, NpgsqlDbType.Numeric),
                new SqlParam("rs", res, NpgsqlDbType.Numeric), new SqlParam("cs", cons, NpgsqlDbType.Numeric),
                new SqlParam("sh", sh, NpgsqlDbType.Numeric),
                d.DeliveryDueDate is null ? new SqlParam("dd", null, NpgsqlDbType.Date) : new SqlParam("dd", d.DeliveryDueDate.Value, NpgsqlDbType.Date),
                d.ExpiresAt is null ? new SqlParam("ex", null, NpgsqlDbType.TimestampTz) : new SqlParam("ex", d.ExpiresAt.Value, NpgsqlDbType.TimestampTz),
                new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));

    public async Task UpdateReservationAsync(MaterialReservationDto d, decimal res, decimal cons, decimal sh, CancellationToken ct)
    {
        var n = await db.ExecuteAsync(
            "UPDATE inventory.material_reservation SET reserved_qty=@rs,consumed_qty=@cs,shortage_qty=@sh,status=@st,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("rs", res, NpgsqlDbType.Numeric),
                new SqlParam("cs", cons, NpgsqlDbType.Numeric), new SqlParam("sh", sh, NpgsqlDbType.Numeric), new SqlParam("st", d.Status))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<PagedResult<ProductSubstituteDto>> ListSubstitutesAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync(
            "SELECT id,primary_item_code,substitute_item_code,conversion_rate,priority_order,is_active,row_version,created_at FROM inventory.product_substitute WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR primary_item_code ILIKE @q OR substitute_item_code ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (new ProductSubstituteDto(r.GetGuid(0), r.GetString(1), r.GetString(2), DecimalText.Format(r.GetDecimal(3)), r.GetInt32(4), r.GetBoolean(5), r.GetInt64(6)), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(7), r.GetGuid(0))),
            page, ct, P(page));

    public Task InsertSubstituteAsync(ProductSubstituteDto d, decimal rate, Guid by, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO inventory.product_substitute (tenant_id,company_id,id,primary_item_code,substitute_item_code,conversion_rate,priority_order,is_active,created_by) VALUES (@tenant,@company,@id,@pi,@si,@cr,@po,@ac,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("pi", d.PrimaryItemCode), new SqlParam("si", d.SubstituteItemCode),
                new SqlParam("cr", rate, NpgsqlDbType.Numeric), new SqlParam("po", d.PriorityOrder), new SqlParam("ac", d.IsActive), new SqlParam("by", by)));

    public Task<PagedResult<ProductionMaterialSnapshotDto>> ListSnapshotsAsync(string? poNo, PageRequest page, CancellationToken ct)
        => db.QueryPageAsync(
            "SELECT id,production_order_no,item_code,generation_no,planned_qty,issued_qty,returned_qty,wip_transfer_excluded_qty,net_consumed_qty,actual_material_cost,unit_cost,is_stale,completion_mark,row_version,created_at FROM mfg.production_material_snapshot WHERE tenant_id=@tenant AND company_id=@company AND (@po::text IS NULL OR production_order_no=@po) AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR production_order_no ILIKE @q OR item_code ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (new ProductionMaterialSnapshotDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt32(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), r.GetBoolean(11), r.GetFieldValue<DateTimeOffset>(12), r.GetInt64(13)), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(14), r.GetGuid(0))),
            page, ct, P(page, SqlParam.Text("po", poNo)));

    public Task<int> GetLatestSnapshotGenerationAsync(string poNo, string itemCode, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT COALESCE(MAX(generation_no), 0)::int FROM mfg.production_material_snapshot WHERE tenant_id=@tenant AND company_id=@company AND production_order_no=@po AND item_code=@ic",
            r => r.GetInt32(0), ct, C(new SqlParam("po", poNo), new SqlParam("ic", itemCode)));

    public Task MarkPriorSnapshotsStaleAsync(string poNo, string itemCode, CancellationToken ct)
        => db.ExecuteAsync(
            "UPDATE mfg.production_material_snapshot SET is_stale=true,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND production_order_no=@po AND item_code=@ic AND is_stale=false",
            ct, C(new SqlParam("po", poNo), new SqlParam("ic", itemCode)));

    public Task InsertSnapshotAsync(ProductionMaterialSnapshotDto d, decimal planned, decimal issued, decimal returned, decimal wipExcl, decimal net, decimal cost, decimal unitCost, Guid by, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO mfg.production_material_snapshot (tenant_id,company_id,id,production_order_no,item_code,generation_no,planned_qty,issued_qty,returned_qty,wip_transfer_excluded_qty,net_consumed_qty,actual_material_cost,unit_cost,is_stale,completion_mark,created_by) VALUES (@tenant,@company,@id,@po,@ic,@gn,@pq,@iq,@rq,@wq,@nq,@ac,@uc,@st,@cm,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("po", d.ProductionOrderNo), new SqlParam("ic", d.ItemCode), new SqlParam("gn", d.GenerationNo),
                new SqlParam("pq", planned, NpgsqlDbType.Numeric), new SqlParam("iq", issued, NpgsqlDbType.Numeric),
                new SqlParam("rq", returned, NpgsqlDbType.Numeric), new SqlParam("wq", wipExcl, NpgsqlDbType.Numeric),
                new SqlParam("nq", net, NpgsqlDbType.Numeric), new SqlParam("ac", cost, NpgsqlDbType.Numeric),
                new SqlParam("uc", unitCost, NpgsqlDbType.Numeric), new SqlParam("st", d.IsStale),
                new SqlParam("cm", d.CompletionMark, NpgsqlDbType.TimestampTz), new SqlParam("by", by)));

    public Task<PagedResult<QcInspectionBatchDto>> ListQcBatchesAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync(
            "SELECT id,batch_no,flow_type,entry_mode,item_code,lot_no,aql_level,inspected_qty,passed_qty,batch_nonconforming_qty,criteria_summary_json::text,disposition,inspected_by,approved_by,row_version,created_at FROM qms.inspection_batch WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR batch_no ILIKE @q OR item_code ILIKE @q OR lot_no ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadQc(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(15), r.GetGuid(0))), page, ct, P(page));

    public Task<QcInspectionBatchDto?> GetQcBatchAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT id,batch_no,flow_type,entry_mode,item_code,lot_no,aql_level,inspected_qty,passed_qty,batch_nonconforming_qty,criteria_summary_json::text,disposition,inspected_by,approved_by,row_version FROM qms.inspection_batch WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadQc, ct, C(new SqlParam("id", id)));

    public Task InsertQcBatchAsync(QcInspectionBatchDto d, decimal inspected, decimal passed, decimal nonconf, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO qms.inspection_batch (tenant_id,company_id,id,batch_no,flow_type,entry_mode,item_code,lot_no,aql_level,inspected_qty,passed_qty,batch_nonconforming_qty,criteria_summary_json,disposition,inspected_by) VALUES (@tenant,@company,@id,@bn,@ft,@em,@ic,@ln,@aq,@iq,@pq,@nq,@cj::jsonb,@dp,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("bn", d.BatchNo), new SqlParam("ft", d.FlowType), new SqlParam("em", d.EntryMode),
                new SqlParam("ic", d.ItemCode), new SqlParam("ln", d.LotNo), new SqlParam("aq", d.AqlLevel),
                new SqlParam("iq", inspected, NpgsqlDbType.Numeric), new SqlParam("pq", passed, NpgsqlDbType.Numeric),
                new SqlParam("nq", nonconf, NpgsqlDbType.Numeric), new SqlParam("cj", d.CriteriaSummaryJson),
                new SqlParam("dp", d.Disposition), new SqlParam("by", d.InspectedBy)));

    public async Task UpdateQcBatchAsync(QcInspectionBatchDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync(
            "UPDATE qms.inspection_batch SET disposition=@dp,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("dp", d.Disposition), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<PagedResult<OrderPriorityProgressDto>> ListOrderProgressAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync(
            "SELECT id,order_no,line_no,item_code,priority_level,ordered_qty,reserved_qty,delivered_qty,invoiced_qty,fulfillment_status,delivery_due_date,row_version,created_at FROM sales.order_priority_progress WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR order_no ILIKE @q OR item_code ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadProg(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(12), r.GetGuid(0))), page, ct, P(page));

    public Task<OrderPriorityProgressDto?> GetOrderProgressAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT id,order_no,line_no,item_code,priority_level,ordered_qty,reserved_qty,delivered_qty,invoiced_qty,fulfillment_status,delivery_due_date,row_version FROM sales.order_priority_progress WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadProg, ct, C(new SqlParam("id", id)));

    public Task InsertOrderProgressAsync(OrderPriorityProgressDto d, decimal ord, decimal res, decimal del, decimal inv, Guid by, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO sales.order_priority_progress (tenant_id,company_id,id,order_no,line_no,item_code,priority_level,ordered_qty,reserved_qty,delivered_qty,invoiced_qty,fulfillment_status,delivery_due_date,created_by) VALUES (@tenant,@company,@id,@on,@ln,@ic,@pl,@oq,@rq,@dq,@iq,@fs,@dd,@by) ON CONFLICT (tenant_id,company_id,order_no,line_no) DO UPDATE SET priority_level=EXCLUDED.priority_level,reserved_qty=EXCLUDED.reserved_qty,delivered_qty=EXCLUDED.delivered_qty,invoiced_qty=EXCLUDED.invoiced_qty,fulfillment_status=EXCLUDED.fulfillment_status,delivery_due_date=EXCLUDED.delivery_due_date,row_version=sales.order_priority_progress.row_version+1",
            ct, C(new SqlParam("id", d.Id), new SqlParam("on", d.OrderNo), new SqlParam("ln", d.LineNo), new SqlParam("ic", d.ItemCode),
                new SqlParam("pl", d.PriorityLevel), new SqlParam("oq", ord, NpgsqlDbType.Numeric), new SqlParam("rq", res, NpgsqlDbType.Numeric),
                new SqlParam("dq", del, NpgsqlDbType.Numeric), new SqlParam("iq", inv, NpgsqlDbType.Numeric), new SqlParam("fs", d.FulfillmentStatus),
                d.DeliveryDueDate is null ? new SqlParam("dd", null, NpgsqlDbType.Date) : new SqlParam("dd", d.DeliveryDueDate.Value, NpgsqlDbType.Date),
                new SqlParam("by", by)));

    public async Task UpdateOrderProgressAsync(OrderPriorityProgressDto d, decimal res, decimal del, decimal inv, CancellationToken ct)
    {
        var n = await db.ExecuteAsync(
            "UPDATE sales.order_priority_progress SET priority_level=@pl,reserved_qty=@rq,delivered_qty=@dq,invoiced_qty=@iq,fulfillment_status=@fs,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("pl", d.PriorityLevel),
                new SqlParam("rq", res, NpgsqlDbType.Numeric), new SqlParam("dq", del, NpgsqlDbType.Numeric),
                new SqlParam("iq", inv, NpgsqlDbType.Numeric), new SqlParam("fs", d.FulfillmentStatus))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static MaterialReservationDto ReadRes(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt32(6), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), r.IsDBNull(11) ? null : DateOnly.FromDateTime(r.GetDateTime(11)), r.IsDBNull(12) ? null : r.GetFieldValue<DateTimeOffset>(12), r.GetString(13), r.GetGuid(14), r.GetInt64(15));
    private static QcInspectionBatchDto ReadQc(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), r.GetString(10), r.GetString(11), r.GetGuid(12), r.IsDBNull(13) ? null : r.GetGuid(13), r.GetInt64(14));
    private static OrderPriorityProgressDto ReadProg(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetInt32(2), r.GetString(3), r.GetInt32(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.IsDBNull(10) ? null : DateOnly.FromDateTime(r.GetDateTime(10)), r.GetInt64(11));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
    private SqlParam[] P(PageRequest page, params SqlParam[] extra) { var (ts, id) = KeysetCursor.DecodeTimeId(page.Cursor); return C([SqlParam.Timestamp("c_ts", ts), SqlParam.Uuid("c_id", id), SqlParam.Text("q", page.SearchPrefixPattern), .. extra]); }
}

public static class VerpPracticesInfrastructureModule
{
    public static IServiceCollection AddVerpPracticesModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, VerpPracticesPermissionModule>();
        services.AddScoped<IVerpPracticesStore, VerpPracticesStore>();
        services.AddScoped<VerpPracticesService>();
        return services;
    }
}
