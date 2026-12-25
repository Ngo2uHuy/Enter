using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.VerpGapClosure.Application;
using Erp.Core.Modules.VerpGapClosure.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.VerpGapClosure;

public sealed class VerpGapClosureStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IVerpGapClosureStore
{
    public async Task<IReadOnlyList<ProductionMoldDto>> ListMoldsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,mold_code,mold_name,work_step_code,cavity_count,cycle_time_seconds,shot_count,max_shot_count,status,row_version FROM mfg.production_mold WHERE tenant_id=@tenant AND company_id=@company ORDER BY mold_code LIMIT 200",
            r => new ProductionMoldDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4), DecimalText.Format(r.GetDecimal(5)), r.GetInt32(6), r.GetInt32(7), r.GetString(8), r.GetInt64(9)), ct, C()).ConfigureAwait(false);

    public Task InsertMoldAsync(ProductionMoldDto d, decimal cycleSec, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.production_mold (tenant_id,company_id,id,mold_code,mold_name,work_step_code,cavity_count,cycle_time_seconds,shot_count,max_shot_count,status,created_by) VALUES (@tenant,@company,@id,@mc,@mn,@ws,@cav,@cyc,@sc,@msc,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("mc", d.MoldCode), new SqlParam("mn", d.MoldName), new SqlParam("ws", d.WorkStepCode), new SqlParam("cav", d.CavityCount), new SqlParam("cyc", cycleSec, NpgsqlDbType.Numeric), new SqlParam("sc", d.ShotCount), new SqlParam("msc", d.MaxShotCount), new SqlParam("st", d.Status), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<ProductSemiDto>> ListSemisAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,semi_code,semi_name,parent_item_code,work_step_code,loss_rate_pct,is_active,row_version FROM mfg.product_semi WHERE tenant_id=@tenant AND company_id=@company ORDER BY semi_code LIMIT 200",
            r => new ProductSemiDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), r.GetBoolean(6), r.GetInt64(7)), ct, C()).ConfigureAwait(false);

    public Task InsertSemiAsync(ProductSemiDto d, decimal lossPct, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.product_semi (tenant_id,company_id,id,semi_code,semi_name,parent_item_code,work_step_code,loss_rate_pct,is_active,created_by) VALUES (@tenant,@company,@id,@sc,@sn,@pi,@ws,@lp,true,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sc", d.SemiCode), new SqlParam("sn", d.SemiName), new SqlParam("pi", d.ParentItemCode), new SqlParam("ws", d.WorkStepCode), new SqlParam("lp", lossPct, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<MonthPlanDto>> ListMonthPlansAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,plan_code,period_ym,item_code,target_qty,completed_qty,status,row_version FROM mfg.month_plan WHERE tenant_id=@tenant AND company_id=@company ORDER BY period_ym DESC, plan_code LIMIT 200",
            r => new MonthPlanDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetInt64(7)), ct, C()).ConfigureAwait(false);

    public Task InsertMonthPlanAsync(MonthPlanDto d, decimal targetQty, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.month_plan (tenant_id,company_id,id,plan_code,period_ym,item_code,target_qty,completed_qty,status,created_by) VALUES (@tenant,@company,@id,@pc,@ym,@ic,@tq,0,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("pc", d.PlanCode), new SqlParam("ym", d.PeriodYm), new SqlParam("ic", d.ItemCode), new SqlParam("tq", targetQty, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<ProductionTurnShiftDto>> ListTurnShiftsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,schedule_date,shift_code,line_code,work_step_code,planned_qty,row_version FROM mfg.production_turn_shift WHERE tenant_id=@tenant AND company_id=@company ORDER BY schedule_date DESC LIMIT 200",
            r => new ProductionTurnShiftDto(r.GetGuid(0), DateOnly.FromDateTime(r.GetDateTime(1)), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), r.GetInt64(6)), ct, C()).ConfigureAwait(false);

    public Task InsertTurnShiftAsync(ProductionTurnShiftDto d, decimal plannedQty, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.production_turn_shift (tenant_id,company_id,id,schedule_date,shift_code,line_code,work_step_code,planned_qty,created_by) VALUES (@tenant,@company,@id,@sd,@sc,@lc,@ws,@pq,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sd", d.ScheduleDate, NpgsqlDbType.Date), new SqlParam("sc", d.ShiftCode), new SqlParam("lc", d.LineCode), new SqlParam("ws", d.WorkStepCode), new SqlParam("pq", plannedQty, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<OutsourceTrackDto>> ListOutsourceTracksAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,track_no,outsource_req_no,supplier_code,item_code,issued_material_qty,received_output_qty,scrap_qty,status,row_version FROM mfg.outsource_track WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200",
            r => new OutsourceTrackDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetString(8), r.GetInt64(9)), ct, C()).ConfigureAwait(false);

    public Task InsertOutsourceTrackAsync(OutsourceTrackDto d, decimal issued, decimal received, decimal scrap, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.outsource_track (tenant_id,company_id,id,track_no,outsource_req_no,supplier_code,item_code,issued_material_qty,received_output_qty,scrap_qty,status,created_by) VALUES (@tenant,@company,@id,@tn,@rn,@sc,@ic,@im,@ro,@sq,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("tn", d.TrackNo), new SqlParam("rn", d.OutsourceReqNo), new SqlParam("sc", d.SupplierCode), new SqlParam("ic", d.ItemCode), new SqlParam("im", issued, NpgsqlDbType.Numeric), new SqlParam("ro", received, NpgsqlDbType.Numeric), new SqlParam("sq", scrap, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<ProductPurityCalcDto>> ListPurityCalcsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,calc_no,item_code,lot_no,raw_qty,standard_purity_pct,actual_purity_pct,adjusted_qty,row_version FROM inventory.product_purity_calc WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200",
            r => new ProductPurityCalcDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetInt64(8)), ct, C()).ConfigureAwait(false);

    public Task InsertPurityCalcAsync(ProductPurityCalcDto d, decimal raw, decimal std, decimal act, decimal adj, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.product_purity_calc (tenant_id,company_id,id,calc_no,item_code,lot_no,raw_qty,standard_purity_pct,actual_purity_pct,adjusted_qty,created_by) VALUES (@tenant,@company,@id,@cn,@ic,@ln,@rq,@sp,@ap,@aq,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("cn", d.CalcNo), new SqlParam("ic", d.ItemCode), new SqlParam("ln", d.LotNo), new SqlParam("rq", raw, NpgsqlDbType.Numeric), new SqlParam("sp", std, NpgsqlDbType.Numeric), new SqlParam("ap", act, NpgsqlDbType.Numeric), new SqlParam("aq", adj, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<ProductPropertyDto>> ListPropertiesAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,property_code,property_name,data_type,unit_label,is_active,row_version FROM inventory.product_property WHERE tenant_id=@tenant AND company_id=@company ORDER BY property_code LIMIT 200",
            r => new ProductPropertyDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), r.GetBoolean(5), r.GetInt64(6)), ct, C()).ConfigureAwait(false);

    public Task InsertPropertyAsync(ProductPropertyDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.product_property (tenant_id,company_id,id,property_code,property_name,data_type,unit_label,is_active,created_by) VALUES (@tenant,@company,@id,@pc,@pn,@dt,@ul,true,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("pc", d.PropertyCode), new SqlParam("pn", d.PropertyName), new SqlParam("dt", d.DataType), new SqlParam("ul", d.UnitLabel, NpgsqlDbType.Text), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<InventoryRotationDto>> ListRotationsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,period_ym,warehouse_code,item_code,avg_inventory_value,cogs_period_value,turnover_ratio,days_on_hand,row_version FROM inventory.inventory_rotation_snapshot WHERE tenant_id=@tenant AND company_id=@company ORDER BY period_ym DESC, item_code LIMIT 200",
            r => new InventoryRotationDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetInt64(8)), ct, C()).ConfigureAwait(false);

    public Task InsertRotationAsync(InventoryRotationDto d, decimal avgInv, decimal cogs, decimal ratio, decimal doh, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.inventory_rotation_snapshot (tenant_id,company_id,id,period_ym,warehouse_code,item_code,avg_inventory_value,cogs_period_value,turnover_ratio,days_on_hand,created_by) VALUES (@tenant,@company,@id,@ym,@wh,@ic,@ai,@cg,@tr,@dh,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ym", d.PeriodYm), new SqlParam("wh", d.WarehouseCode), new SqlParam("ic", d.ItemCode), new SqlParam("ai", avgInv, NpgsqlDbType.Numeric), new SqlParam("cg", cogs, NpgsqlDbType.Numeric), new SqlParam("tr", ratio, NpgsqlDbType.Numeric), new SqlParam("dh", doh, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<MaterialCalcRunDto>> ListMaterialCalcsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,calc_no,period_ym,item_code,gross_required_qty,on_hand_qty,on_order_qty,net_purchase_qty,row_version FROM purchasing.material_calc_run WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200",
            r => new MaterialCalcRunDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetInt64(8)), ct, C()).ConfigureAwait(false);

    public Task InsertMaterialCalcAsync(MaterialCalcRunDto d, decimal gross, decimal onHand, decimal onOrder, decimal netBuy, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO purchasing.material_calc_run (tenant_id,company_id,id,calc_no,period_ym,item_code,gross_required_qty,on_hand_qty,on_order_qty,net_purchase_qty,created_by) VALUES (@tenant,@company,@id,@cn,@ym,@ic,@gr,@oh,@oo,@nb,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("cn", d.CalcNo), new SqlParam("ym", d.PeriodYm), new SqlParam("ic", d.ItemCode), new SqlParam("gr", gross, NpgsqlDbType.Numeric), new SqlParam("oh", onHand, NpgsqlDbType.Numeric), new SqlParam("oo", onOrder, NpgsqlDbType.Numeric), new SqlParam("nb", netBuy, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<SupplierPriceListDto>> ListSupplierPricesAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,supplier_code,item_code,uom_code,min_qty,unit_price,currency_code,valid_from,valid_to,is_active,row_version FROM purchasing.supplier_price_list WHERE tenant_id=@tenant AND company_id=@company ORDER BY valid_from DESC LIMIT 200",
            r => new SupplierPriceListDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), DateOnly.FromDateTime(r.GetDateTime(7)), r.IsDBNull(8) ? null : DateOnly.FromDateTime(r.GetDateTime(8)), r.GetBoolean(9), r.GetInt64(10)), ct, C()).ConfigureAwait(false);

    public Task InsertSupplierPriceAsync(SupplierPriceListDto d, decimal minQty, decimal price, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO purchasing.supplier_price_list (tenant_id,company_id,id,supplier_code,item_code,uom_code,min_qty,unit_price,currency_code,valid_from,valid_to,is_active,created_by) VALUES (@tenant,@company,@id,@sc,@ic,@uc,@mq,@up,@cc,@vf,@vt,true,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sc", d.SupplierCode), new SqlParam("ic", d.ItemCode), new SqlParam("uc", d.UomCode), new SqlParam("mq", minQty, NpgsqlDbType.Numeric), new SqlParam("up", price, NpgsqlDbType.Numeric), new SqlParam("cc", d.CurrencyCode), new SqlParam("vf", d.ValidFrom, NpgsqlDbType.Date), new SqlParam("vt", d.ValidTo, NpgsqlDbType.Date), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<TimekeepingSymbolDto>> ListSymbolsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,symbol_code,symbol_name,symbol_kind,work_unit_factor,is_paid,row_version FROM hrm.timekeeping_symbol WHERE tenant_id=@tenant AND company_id=@company ORDER BY symbol_code LIMIT 200",
            r => new TimekeepingSymbolDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetBoolean(5), r.GetInt64(6)), ct, C()).ConfigureAwait(false);

    public Task InsertSymbolAsync(TimekeepingSymbolDto d, decimal factor, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO hrm.timekeeping_symbol (tenant_id,company_id,id,symbol_code,symbol_name,symbol_kind,work_unit_factor,is_paid,created_by) VALUES (@tenant,@company,@id,@sc,@sn,@sk,@wf,@ip,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sc", d.SymbolCode), new SqlParam("sn", d.SymbolName), new SqlParam("sk", d.SymbolKind), new SqlParam("wf", factor, NpgsqlDbType.Numeric), new SqlParam("ip", d.IsPaid), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<DepartmentCalendarDto>> ListDeptCalendarsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,department_code,calendar_date,day_kind,shift_code,note,row_version FROM hrm.department_calendar WHERE tenant_id=@tenant AND company_id=@company ORDER BY calendar_date DESC LIMIT 200",
            r => new DepartmentCalendarDto(r.GetGuid(0), r.GetString(1), DateOnly.FromDateTime(r.GetDateTime(2)), r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), r.GetInt64(6)), ct, C()).ConfigureAwait(false);

    public Task InsertDeptCalendarAsync(DepartmentCalendarDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO hrm.department_calendar (tenant_id,company_id,id,department_code,calendar_date,day_kind,shift_code,note,created_by) VALUES (@tenant,@company,@id,@dc,@cd,@dk,@sc,@nt,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("dc", d.DepartmentCode), new SqlParam("cd", d.CalendarDate, NpgsqlDbType.Date), new SqlParam("dk", d.DayKind), new SqlParam("sc", d.ShiftCode, NpgsqlDbType.Text), new SqlParam("nt", d.Note, NpgsqlDbType.Text), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<BarcodeConfigDto>> ListBarcodeConfigsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,config_code,standard_kind,prefix,pattern_template,is_active,row_version FROM platform.barcode_config WHERE tenant_id=@tenant AND company_id=@company ORDER BY config_code LIMIT 200",
            r => new BarcodeConfigDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetBoolean(5), r.GetInt64(6)), ct, C()).ConfigureAwait(false);

    public Task InsertBarcodeConfigAsync(BarcodeConfigDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.barcode_config (tenant_id,company_id,id,config_code,standard_kind,prefix,pattern_template,is_active,created_by) VALUES (@tenant,@company,@id,@cc,@sk,@pf,@pt,true,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("cc", d.ConfigCode), new SqlParam("sk", d.StandardKind), new SqlParam("pf", d.Prefix), new SqlParam("pt", d.PatternTemplate), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<UserNotificationDto>> ListNotificationsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,title,body,severity,ref_route,is_read,created_at,row_version FROM platform.user_notification WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200",
            r => new UserNotificationDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), r.GetBoolean(5), r.GetFieldValue<DateTimeOffset>(6), r.GetInt64(7)), ct, C()).ConfigureAwait(false);

    public Task InsertNotificationAsync(UserNotificationDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.user_notification (tenant_id,company_id,id,title,body,severity,ref_route,is_read,created_by,created_at) VALUES (@tenant,@company,@id,@tt,@bd,@sv,@rr,false,@by,@at)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("tt", d.Title), new SqlParam("bd", d.Body), new SqlParam("sv", d.Severity), new SqlParam("rr", d.RefRoute, NpgsqlDbType.Text), new SqlParam("by", actor), new SqlParam("at", d.CreatedAt, NpgsqlDbType.TimestampTz)));

    public async Task<UserNotificationDto?> MarkNotificationReadAsync(Guid id, long expectedVersion, CancellationToken ct)
    {
        var updated = await db.QuerySingleOrDefaultAsync(
            "UPDATE platform.user_notification SET is_read=true, row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver RETURNING id,title,body,severity,ref_route,is_read,created_at,row_version",
            r => new UserNotificationDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), r.GetBoolean(5), r.GetFieldValue<DateTimeOffset>(6), r.GetInt64(7)),
            ct, C(new SqlParam("id", id), new SqlParam("ver", expectedVersion))).ConfigureAwait(false);
        if (updated is null)
        {
            var exists = await db.QuerySingleOrDefaultAsync("SELECT 1 FROM platform.user_notification WHERE tenant_id=@tenant AND company_id=@company AND id=@id", r => r.GetInt32(0), ct, C(new SqlParam("id", id))).ConfigureAwait(false);
            if (exists == 1) throw new ErpException(PlatformErrors.VersionMismatch());
            return null;
        }
        return updated;
    }

    public async Task<IReadOnlyList<UserGuideDto>> ListGuidesAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,guide_code,module_code,title,content_md,is_published,row_version FROM platform.user_guide WHERE tenant_id=@tenant AND company_id=@company ORDER BY module_code, guide_code LIMIT 200",
            r => new UserGuideDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetBoolean(5), r.GetInt64(6)), ct, C()).ConfigureAwait(false);

    public Task InsertGuideAsync(UserGuideDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.user_guide (tenant_id,company_id,id,guide_code,module_code,title,content_md,is_published,created_by) VALUES (@tenant,@company,@id,@gc,@mc,@tt,@md,true,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("gc", d.GuideCode), new SqlParam("mc", d.ModuleCode), new SqlParam("tt", d.Title), new SqlParam("md", d.ContentMd), new SqlParam("by", actor)));

    private SqlParam[] C(params SqlParam[] extra) =>
        [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
}

public static class VerpGapClosureInfrastructureModule
{
    public static IServiceCollection AddVerpGapClosureSuite(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, VerpGapClosurePermissionModule>();
        services.AddScoped<IVerpGapClosureStore, VerpGapClosureStore>();
        services.AddScoped<VerpGapClosureService>();
        services.AddScoped<IMcpToolProvider, VerpGapClosureMcpToolProvider>();
        return services;
    }
}
