using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.VerpExtendedSuite.Application;
using Erp.Core.Modules.VerpExtendedSuite.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.VerpExtendedSuite;

public sealed class VerpExtendedSuiteStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IVerpExtendedSuiteStore
{
    public async Task<IReadOnlyList<WorkStepDto>> ListWorkStepsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,step_code,step_name,mold_code,target_qty_per_hour,row_version FROM mfg.work_step WHERE tenant_id=@tenant AND company_id=@company ORDER BY step_code",
            r => new WorkStepDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetInt64(5)), ct, C()).ConfigureAwait(false);
    public Task InsertWorkStepAsync(WorkStepDto d, decimal tq, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.work_step (tenant_id,company_id,id,step_code,step_name,mold_code,target_qty_per_hour,created_by) VALUES (@tenant,@company,@id,@sc,@sn,@mc,@tq,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sc", d.StepCode), new SqlParam("sn", d.StepName), new SqlParam("mc", d.MoldCode, NpgsqlDbType.Text), new SqlParam("tq", tq, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<ProductionPlanDto>> ListProductionPlansAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,plan_no,period_ym,item_code,planned_qty,shift_code,status,row_version FROM mfg.production_plan WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200",
            r => new ProductionPlanDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetString(6), r.GetInt64(7)), ct, C()).ConfigureAwait(false);
    public Task InsertProductionPlanAsync(ProductionPlanDto d, decimal qty, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.production_plan (tenant_id,company_id,id,plan_no,period_ym,item_code,planned_qty,shift_code,status,created_by) VALUES (@tenant,@company,@id,@no,@ym,@it,@q,@sc,'scheduled',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.PlanNo), new SqlParam("ym", d.PeriodYm), new SqlParam("it", d.ItemCode), new SqlParam("q", qty, NpgsqlDbType.Numeric), new SqlParam("sc", d.ShiftCode), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<ProductionAssignmentDto>> ListProductionAssignmentsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,assign_no,production_order_no,step_code,work_center_code,assigned_qty,completed_qty,status,row_version FROM mfg.production_assignment WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200", ReadAssign, ct, C()).ConfigureAwait(false);
    public Task<ProductionAssignmentDto?> GetProductionAssignmentAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,assign_no,production_order_no,step_code,work_center_code,assigned_qty,completed_qty,status,row_version FROM mfg.production_assignment WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadAssign, ct, C(new SqlParam("id", id)));
    public Task InsertProductionAssignmentAsync(ProductionAssignmentDto d, decimal qty, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.production_assignment (tenant_id,company_id,id,assign_no,production_order_no,step_code,work_center_code,assigned_qty,completed_qty,status,created_by) VALUES (@tenant,@company,@id,@no,@po,@sc,@wc,@q,0,'assigned',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.AssignNo), new SqlParam("po", d.ProductionOrderNo), new SqlParam("sc", d.StepCode), new SqlParam("wc", d.WorkCenterCode), new SqlParam("q", qty, NpgsqlDbType.Numeric), new SqlParam("by", actor)));
    public async Task UpdateProductionAssignmentProgressAsync(Guid id, decimal completedQty, string status, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE mfg.production_assignment SET completed_qty=@cq,status=@st,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver", ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("cq", completedQty, NpgsqlDbType.Numeric), new SqlParam("st", status))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<OutsourceRequestDto>> ListOutsourceRequestsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,outsource_no,outsource_kind,production_order_no,vendor_code,item_or_step_code,qty,status,created_by,approved_by,row_version FROM mfg.outsource_request WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200", ReadOut, ct, C()).ConfigureAwait(false);
    public Task<OutsourceRequestDto?> GetOutsourceRequestAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,outsource_no,outsource_kind,production_order_no,vendor_code,item_or_step_code,qty,status,created_by,approved_by,row_version FROM mfg.outsource_request WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadOut, ct, C(new SqlParam("id", id)));
    public Task InsertOutsourceRequestAsync(OutsourceRequestDto d, decimal qty, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.outsource_request (tenant_id,company_id,id,outsource_no,outsource_kind,production_order_no,vendor_code,item_or_step_code,qty,status,created_by) VALUES (@tenant,@company,@id,@no,@k,@po,@v,@is,@q,'draft',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.OutsourceNo), new SqlParam("k", d.OutsourceKind), new SqlParam("po", d.ProductionOrderNo), new SqlParam("v", d.VendorCode), new SqlParam("is", d.ItemOrStepCode), new SqlParam("q", qty, NpgsqlDbType.Numeric), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateOutsourceRequestAsync(Guid id, string status, Guid actor, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE mfg.outsource_request SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver", ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status), new SqlParam("ab", actor))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<LaborLogDto>> ListLaborLogsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,production_order_no,step_code,employee_code,work_date,hours_worked,good_qty FROM mfg.labor_log WHERE tenant_id=@tenant AND company_id=@company ORDER BY work_date DESC LIMIT 200",
            r => new LaborLogDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DateOnly.FromDateTime(r.GetDateTime(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6))), ct, C()).ConfigureAwait(false);
    public Task InsertLaborLogAsync(LaborLogDto d, decimal hrs, decimal gq, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.labor_log (tenant_id,company_id,id,production_order_no,step_code,employee_code,work_date,hours_worked,good_qty,created_by) VALUES (@tenant,@company,@id,@po,@sc,@emp,@wd,@h,@g,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("po", d.ProductionOrderNo), new SqlParam("sc", d.StepCode), new SqlParam("emp", d.EmployeeCode), new SqlParam("wd", d.WorkDate, NpgsqlDbType.Date), new SqlParam("h", hrs, NpgsqlDbType.Numeric), new SqlParam("g", gq, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<QualityStandardDto>> ListQualityStandardsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,standard_code,standard_name,error_code,severity,tolerance_spec FROM qms.quality_standard WHERE tenant_id=@tenant AND company_id=@company ORDER BY standard_code",
            r => new QualityStandardDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5)), ct, C()).ConfigureAwait(false);
    public Task InsertQualityStandardAsync(QualityStandardDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO qms.quality_standard (tenant_id,company_id,id,standard_code,standard_name,error_code,severity,tolerance_spec,created_by) VALUES (@tenant,@company,@id,@sc,@sn,@ec,@sv,@ts,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sc", d.StandardCode), new SqlParam("sn", d.StandardName), new SqlParam("ec", d.ErrorCode), new SqlParam("sv", d.Severity), new SqlParam("ts", d.ToleranceSpec), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<AqlRuleDto>> ListAqlRulesAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,rule_code,lot_min,lot_max,inspection_level,aql_level,sample_size,accept_num,reject_num FROM qms.aql_sampling_rule WHERE tenant_id=@tenant AND company_id=@company ORDER BY lot_min",
            r => new AqlRuleDto(r.GetGuid(0), r.GetString(1), r.GetInt32(2), r.GetInt32(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), r.GetInt32(6), r.GetInt32(7), r.GetInt32(8)), ct, C()).ConfigureAwait(false);
    public Task InsertAqlRuleAsync(AqlRuleDto d, decimal aql, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO qms.aql_sampling_rule (tenant_id,company_id,id,rule_code,lot_min,lot_max,inspection_level,aql_level,sample_size,accept_num,reject_num,created_by) VALUES (@tenant,@company,@id,@rc,@lmin,@lmax,@il,@aql,@ss,@ac,@re,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("rc", d.RuleCode), new SqlParam("lmin", d.LotMin), new SqlParam("lmax", d.LotMax), new SqlParam("il", d.InspectionLevel), new SqlParam("aql", aql, NpgsqlDbType.Numeric), new SqlParam("ss", d.SampleSize), new SqlParam("ac", d.AcceptNum), new SqlParam("re", d.RejectNum), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<CapaActionDto>> ListCapaActionsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,capa_no,source_batch_no,disposition,root_cause,corrective_plan,due_date,status,created_by,verified_by,row_version FROM qms.capa_action WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200", ReadCapa, ct, C()).ConfigureAwait(false);
    public Task<CapaActionDto?> GetCapaActionAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,capa_no,source_batch_no,disposition,root_cause,corrective_plan,due_date,status,created_by,verified_by,row_version FROM qms.capa_action WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadCapa, ct, C(new SqlParam("id", id)));
    public Task InsertCapaActionAsync(CapaActionDto d, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO qms.capa_action (tenant_id,company_id,id,capa_no,source_batch_no,disposition,root_cause,corrective_plan,due_date,status,created_by) VALUES (@tenant,@company,@id,@no,@sb,@dp,@rc,@cp,@dd,'open',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.CapaNo), new SqlParam("sb", d.SourceBatchNo), new SqlParam("dp", d.Disposition), new SqlParam("rc", d.RootCause), new SqlParam("cp", d.CorrectivePlan), new SqlParam("dd", d.DueDate, NpgsqlDbType.Date), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateCapaActionAsync(Guid id, string status, Guid actor, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE qms.capa_action SET status=@st,verified_by=@vb,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver", ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status), new SqlParam("vb", actor))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<CustomerComplaintDto>> ListComplaintsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,complaint_no,customer_code,sales_order_ref,defect_summary,linked_capa_no,status FROM qms.customer_complaint WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200",
            r => new CustomerComplaintDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), r.GetString(6)), ct, C()).ConfigureAwait(false);
    public Task InsertComplaintAsync(CustomerComplaintDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO qms.customer_complaint (tenant_id,company_id,id,complaint_no,customer_code,sales_order_ref,defect_summary,linked_capa_no,status,created_by) VALUES (@tenant,@company,@id,@no,@cc,@so,@ds,@lc,'open',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.ComplaintNo), new SqlParam("cc", d.CustomerCode), new SqlParam("so", d.SalesOrderRef), new SqlParam("ds", d.DefectSummary), new SqlParam("lc", d.LinkedCapaNo, NpgsqlDbType.Text), new SqlParam("by", actor)));
    public Task ResolveComplaintAsync(Guid id, CancellationToken ct)
        => db.ExecuteAsync("UPDATE qms.customer_complaint SET status='resolved',row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ct, C(new SqlParam("id", id)));

    public async Task<IReadOnlyList<PurchaseSuggestionDto>> ListPurchaseSuggestionsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,suggest_no,source_ref,item_code,suggested_qty,best_vendor_code,best_unit_price,status,created_by,approved_by,row_version FROM purchasing.purchase_suggestion WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200", ReadSug, ct, C()).ConfigureAwait(false);
    public Task<PurchaseSuggestionDto?> GetPurchaseSuggestionAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,suggest_no,source_ref,item_code,suggested_qty,best_vendor_code,best_unit_price,status,created_by,approved_by,row_version FROM purchasing.purchase_suggestion WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadSug, ct, C(new SqlParam("id", id)));
    public Task InsertPurchaseSuggestionAsync(PurchaseSuggestionDto d, decimal qty, decimal? price, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO purchasing.purchase_suggestion (tenant_id,company_id,id,suggest_no,source_ref,item_code,suggested_qty,best_vendor_code,best_unit_price,status,created_by) VALUES (@tenant,@company,@id,@no,@sr,@it,@q,@bv,@bp,'draft',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.SuggestNo), new SqlParam("sr", d.SourceRef), new SqlParam("it", d.ItemCode), new SqlParam("q", qty, NpgsqlDbType.Numeric), new SqlParam("bv", d.BestVendorCode, NpgsqlDbType.Text), new SqlParam("bp", price, NpgsqlDbType.Numeric), new SqlParam("by", d.CreatedBy)));
    public async Task UpdatePurchaseSuggestionAsync(Guid id, string status, Guid actor, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE purchasing.purchase_suggestion SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver", ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status), new SqlParam("ab", actor))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<OutsourcePoDto>> ListOutsourcePosAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,po_no,outsource_req_no,vendor_code,service_fee_vnd,status,created_by,approved_by,row_version FROM purchasing.outsource_po WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200", ReadOutPo, ct, C()).ConfigureAwait(false);
    public Task<OutsourcePoDto?> GetOutsourcePoAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,po_no,outsource_req_no,vendor_code,service_fee_vnd,status,created_by,approved_by,row_version FROM purchasing.outsource_po WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadOutPo, ct, C(new SqlParam("id", id)));
    public Task InsertOutsourcePoAsync(OutsourcePoDto d, decimal fee, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO purchasing.outsource_po (tenant_id,company_id,id,po_no,outsource_req_no,vendor_code,service_fee_vnd,status,created_by) VALUES (@tenant,@company,@id,@no,@rq,@vc,@f,'draft',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.PoNo), new SqlParam("rq", d.OutsourceReqNo), new SqlParam("vc", d.VendorCode), new SqlParam("f", fee, NpgsqlDbType.Numeric), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateOutsourcePoAsync(Guid id, string status, Guid actor, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE purchasing.outsource_po SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver", ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status), new SqlParam("ab", actor))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<PriceTierRuleDto>> ListPriceTiersAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,rule_code,item_code,min_qty,unit_price,discount_pct,net_unit_price FROM sales.price_tier_rule WHERE tenant_id=@tenant AND company_id=@company ORDER BY item_code,min_qty",
            r => new PriceTierRuleDto(r.GetGuid(0), r.GetString(1), r.GetString(2), DecimalText.Format(r.GetDecimal(3)), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6))), ct, C()).ConfigureAwait(false);
    public Task InsertPriceTierAsync(PriceTierRuleDto d, decimal mq, decimal up, decimal dp, decimal np, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO sales.price_tier_rule (tenant_id,company_id,id,rule_code,item_code,min_qty,unit_price,discount_pct,net_unit_price,created_by) VALUES (@tenant,@company,@id,@rc,@it,@mq,@up,@dp,@np,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("rc", d.RuleCode), new SqlParam("it", d.ItemCode), new SqlParam("mq", mq, NpgsqlDbType.Numeric), new SqlParam("up", up, NpgsqlDbType.Numeric), new SqlParam("dp", dp, NpgsqlDbType.Numeric), new SqlParam("np", np, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<OrderCompletionVoucherDto>> ListCompletionVouchersAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,voucher_no,sales_order_no,customer_code,accepted_amount_vnd,completion_date,status,created_by,confirmed_by,row_version FROM sales.order_completion_voucher WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200", ReadComp, ct, C()).ConfigureAwait(false);
    public Task<OrderCompletionVoucherDto?> GetCompletionVoucherAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,voucher_no,sales_order_no,customer_code,accepted_amount_vnd,completion_date,status,created_by,confirmed_by,row_version FROM sales.order_completion_voucher WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadComp, ct, C(new SqlParam("id", id)));
    public Task InsertCompletionVoucherAsync(OrderCompletionVoucherDto d, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO sales.order_completion_voucher (tenant_id,company_id,id,voucher_no,sales_order_no,customer_code,accepted_amount_vnd,completion_date,status,created_by) VALUES (@tenant,@company,@id,@no,@so,@cc,@amt,@cd,'draft',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.VoucherNo), new SqlParam("so", d.SalesOrderNo), new SqlParam("cc", d.CustomerCode), new SqlParam("amt", amt, NpgsqlDbType.Numeric), new SqlParam("cd", d.CompletionDate, NpgsqlDbType.Date), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateCompletionVoucherAsync(Guid id, string status, Guid actor, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE sales.order_completion_voucher SET status=@st,confirmed_by=@cb,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver", ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status), new SqlParam("cb", actor))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<OrderPnlDto>> ListOrderPnlsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,pnl_no,period_ym,sales_order_no,revenue_vnd,cogs_vnd,direct_expense_vnd,net_profit_vnd,pnl_closed,created_by,closed_by,row_version FROM finance.order_pnl_calc WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200", ReadPnl, ct, C()).ConfigureAwait(false);
    public Task<OrderPnlDto?> GetOrderPnlAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,pnl_no,period_ym,sales_order_no,revenue_vnd,cogs_vnd,direct_expense_vnd,net_profit_vnd,pnl_closed,created_by,closed_by,row_version FROM finance.order_pnl_calc WHERE tenant_id=@tenant AND company_id=@company AND id=@id", ReadPnl, ct, C(new SqlParam("id", id)));
    public Task InsertOrderPnlAsync(OrderPnlDto d, decimal rev, decimal cogs, decimal exp, decimal np, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.order_pnl_calc (tenant_id,company_id,id,pnl_no,period_ym,sales_order_no,revenue_vnd,cogs_vnd,direct_expense_vnd,net_profit_vnd,pnl_closed,created_by) VALUES (@tenant,@company,@id,@no,@ym,@so,@rv,@cg,@de,@np,false,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.PnlNo), new SqlParam("ym", d.PeriodYm), new SqlParam("so", d.SalesOrderNo), new SqlParam("rv", rev, NpgsqlDbType.Numeric), new SqlParam("cg", cogs, NpgsqlDbType.Numeric), new SqlParam("de", exp, NpgsqlDbType.Numeric), new SqlParam("np", np, NpgsqlDbType.Numeric), new SqlParam("by", d.CreatedBy)));
    public async Task CloseOrderPnlAsync(Guid id, Guid actor, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.order_pnl_calc SET pnl_closed=true,closed_by=@cb,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver", ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("cb", actor))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<OverheadAllocationDto>> ListOverheadAllocationsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,alloc_no,period_ym,basis,pool_amount_vnd,target_cost_center,allocated_amount_vnd,status FROM finance.overhead_allocation WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200",
            r => new OverheadAllocationDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), r.GetString(7)), ct, C()).ConfigureAwait(false);
    public Task InsertOverheadAllocationAsync(OverheadAllocationDto d, decimal pool, decimal alloc, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.overhead_allocation (tenant_id,company_id,id,alloc_no,period_ym,basis,pool_amount_vnd,target_cost_center,allocated_amount_vnd,status,created_by) VALUES (@tenant,@company,@id,@no,@ym,@b,@p,@cc,@aa,'posted',@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.AllocNo), new SqlParam("ym", d.PeriodYm), new SqlParam("b", d.Basis), new SqlParam("p", pool, NpgsqlDbType.Numeric), new SqlParam("cc", d.TargetCostCenter), new SqlParam("aa", alloc, NpgsqlDbType.Numeric), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<EinvoiceProviderConfigDto>> ListEinvoiceProvidersAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,provider_code,endpoint_url,vault_secret_ref,invoice_series,is_active FROM tax.einvoice_provider_config WHERE tenant_id=@tenant AND company_id=@company ORDER BY provider_code",
            r => new EinvoiceProviderConfigDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetBoolean(5)), ct, C()).ConfigureAwait(false);
    public Task InsertEinvoiceProviderAsync(EinvoiceProviderConfigDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.einvoice_provider_config (tenant_id,company_id,id,provider_code,endpoint_url,vault_secret_ref,invoice_series,is_active,created_by) VALUES (@tenant,@company,@id,@pc,@url,@vr,@sr,true,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("pc", d.ProviderCode), new SqlParam("url", d.EndpointUrl), new SqlParam("vr", d.VaultSecretRef), new SqlParam("sr", d.InvoiceSeries), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<GencodeRuleDto>> ListGencodeRulesAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,object_type,prefix,date_format,seq_digits,next_seq FROM platform.gencode_rule WHERE tenant_id=@tenant AND company_id=@company ORDER BY object_type",
            r => new GencodeRuleDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(4), r.GetInt64(5)), ct, C()).ConfigureAwait(false);
    public Task InsertGencodeRuleAsync(GencodeRuleDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.gencode_rule (tenant_id,company_id,id,object_type,prefix,date_format,seq_digits,next_seq,created_by) VALUES (@tenant,@company,@id,@ot,@pf,@df,@sd,1,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ot", d.ObjectType), new SqlParam("pf", d.Prefix), new SqlParam("df", d.DateFormat), new SqlParam("sd", d.SeqDigits), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<WorkCalendarDto>> ListWorkCalendarAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,holiday_date,holiday_name,is_paid_holiday FROM platform.work_calendar WHERE tenant_id=@tenant AND company_id=@company ORDER BY holiday_date",
            r => new WorkCalendarDto(r.GetGuid(0), DateOnly.FromDateTime(r.GetDateTime(1)), r.GetString(2), r.GetBoolean(3)), ct, C()).ConfigureAwait(false);
    public Task InsertWorkCalendarAsync(WorkCalendarDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.work_calendar (tenant_id,company_id,id,holiday_date,holiday_name,is_paid_holiday,created_by) VALUES (@tenant,@company,@id,@hd,@hn,@ip,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("hd", d.HolidayDate, NpgsqlDbType.Date), new SqlParam("hn", d.HolidayName), new SqlParam("ip", d.IsPaidHoliday), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<SavedReportSnapshotDto>> ListSavedReportsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,snapshot_no,report_code,period_ym,checksum_sha256,created_at FROM analytics.saved_report_snapshot WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT 200",
            r => new SavedReportSnapshotDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetFieldValue<DateTimeOffset>(5)), ct, C()).ConfigureAwait(false);
    public Task InsertSavedReportAsync(SavedReportSnapshotDto d, string summaryJson, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO analytics.saved_report_snapshot (tenant_id,company_id,id,snapshot_no,report_code,period_ym,summary_json,checksum_sha256,created_by) VALUES (@tenant,@company,@id,@no,@rc,@ym,@sj,@cs,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("no", d.SnapshotNo), new SqlParam("rc", d.ReportCode), new SqlParam("ym", d.PeriodYm), new SqlParam("sj", string.IsNullOrWhiteSpace(summaryJson) ? "{}" : summaryJson, NpgsqlDbType.Jsonb), new SqlParam("cs", d.ChecksumSha256), new SqlParam("by", actor)));

    public async Task<IReadOnlyList<ImportMappingProfileDto>> ListImportMappingsAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id,profile_code,target_entity,source_format,column_map_json::text FROM integration.import_mapping_profile WHERE tenant_id=@tenant AND company_id=@company ORDER BY profile_code",
            r => new ImportMappingProfileDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4)), ct, C()).ConfigureAwait(false);
    public Task InsertImportMappingAsync(ImportMappingProfileDto d, Guid actor, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO integration.import_mapping_profile (tenant_id,company_id,id,profile_code,target_entity,source_format,column_map_json,created_by) VALUES (@tenant,@company,@id,@pc,@te,@sf,@cm,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("pc", d.ProfileCode), new SqlParam("te", d.TargetEntity), new SqlParam("sf", d.SourceFormat), new SqlParam("cm", string.IsNullOrWhiteSpace(d.ColumnMapJson) ? "{}" : d.ColumnMapJson, NpgsqlDbType.Jsonb), new SqlParam("by", actor)));

    private static ProductionAssignmentDto ReadAssign(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetInt64(8));
    private static OutsourceRequestDto ReadOut(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetGuid(8), r.IsDBNull(9) ? null : r.GetGuid(9), r.GetInt64(10));
    private static CapaActionDto ReadCapa(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), DateOnly.FromDateTime(r.GetDateTime(6)), r.GetString(7), r.GetGuid(8), r.IsDBNull(9) ? null : r.GetGuid(9), r.GetInt64(10));
    private static PurchaseSuggestionDto ReadSug(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.IsDBNull(5) ? null : r.GetString(5), r.IsDBNull(6) ? null : DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetGuid(8), r.IsDBNull(9) ? null : r.GetGuid(9), r.GetInt64(10));
    private static OutsourcePoDto ReadOutPo(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetGuid(6), r.IsDBNull(7) ? null : r.GetGuid(7), r.GetInt64(8));
    private static OrderCompletionVoucherDto ReadComp(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DateOnly.FromDateTime(r.GetDateTime(5)), r.GetString(6), r.GetGuid(7), r.IsDBNull(8) ? null : r.GetGuid(8), r.GetInt64(9));
    private static OrderPnlDto ReadPnl(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetBoolean(8), r.GetGuid(9), r.IsDBNull(10) ? null : r.GetGuid(10), r.GetInt64(11));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
}

public static class VerpExtendedSuiteInfrastructureModule
{
    public static IServiceCollection AddVerpExtendedSuite(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, VerpExtendedPermissionModule>();
        services.AddScoped<IVerpExtendedSuiteStore, VerpExtendedSuiteStore>();
        services.AddScoped<VerpExtendedSuiteService>();
        services.AddScoped<Erp.Core.Modules.McpIntegration.Contracts.IMcpToolProvider, VerpExtendedSuiteMcpToolProvider>();
        return services;
    }
}
