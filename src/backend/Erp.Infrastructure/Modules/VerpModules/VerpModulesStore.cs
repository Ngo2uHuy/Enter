using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Paging;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.VerpModules.Application;
using Erp.Core.Modules.VerpModules.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.VerpModules;

public sealed class VerpModulesStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IVerpModulesStore
{
    public Task<PagedResult<PoAssignmentDto>> ListPoAssignmentsAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync("SELECT id,assignment_no,suggest_ref_no,supplier_code,assignee_user_id,currency_code,quoted_price,delivery_fee,other_fee,tax_amount,total_landed,is_confirmed,status,created_by,checked_by,approved_by,row_version,created_at FROM purchasing.po_assignment WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR assignment_no ILIKE @q OR supplier_code ILIKE @q OR suggest_ref_no ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadPo(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(17), r.GetGuid(0))), page, ct, P(page));
    public Task<PoAssignmentDto?> GetPoAssignmentAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,assignment_no,suggest_ref_no,supplier_code,assignee_user_id,currency_code,quoted_price,delivery_fee,other_fee,tax_amount,total_landed,is_confirmed,status,created_by,checked_by,approved_by,row_version FROM purchasing.po_assignment WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadPo, ct, C(new SqlParam("id", id)));
    public Task InsertPoAssignmentAsync(PoAssignmentDto d, decimal qp, decimal df, decimal ofee, decimal tax, decimal tot, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO purchasing.po_assignment (tenant_id,company_id,id,assignment_no,suggest_ref_no,supplier_code,assignee_user_id,currency_code,quoted_price,delivery_fee,other_fee,tax_amount,total_landed,is_confirmed,status,created_by) VALUES (@tenant,@company,@id,@an,@sr,@sc,@au,@cc,@qp,@df,@of,@tx,@tl,@ic,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("an", d.AssignmentNo), new SqlParam("sr", d.SuggestRefNo), new SqlParam("sc", d.SupplierCode), new SqlParam("au", d.AssigneeUserId), new SqlParam("cc", d.CurrencyCode), new SqlParam("qp", qp, NpgsqlDbType.Numeric), new SqlParam("df", df, NpgsqlDbType.Numeric), new SqlParam("of", ofee, NpgsqlDbType.Numeric), new SqlParam("tx", tax, NpgsqlDbType.Numeric), new SqlParam("tl", tot, NpgsqlDbType.Numeric), new SqlParam("ic", d.IsConfirmed), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdatePoAssignmentAsync(PoAssignmentDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE purchasing.po_assignment SET is_confirmed=@ic,status=@st,checked_by=@cb,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("ic", d.IsConfirmed), new SqlParam("st", d.Status), SqlParam.Uuid("cb", d.CheckedBy), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<PagedResult<StockPackageDto>> ListPackagesAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync("SELECT id,package_code,warehouse_code,location_path_code,item_code,primary_qty,secondary_qty,parent_package_id,expiry_date,status,row_version,created_at FROM inventory.stock_package WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR package_code ILIKE @q OR item_code ILIKE @q OR warehouse_code ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadPkg(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(11), r.GetGuid(0))), page, ct, P(page));
    public Task<StockPackageDto?> GetPackageAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,package_code,warehouse_code,location_path_code,item_code,primary_qty,secondary_qty,parent_package_id,expiry_date,status,row_version FROM inventory.stock_package WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadPkg, ct, C(new SqlParam("id", id)));
    public Task InsertPackageAsync(StockPackageDto d, decimal pri, decimal sec, Guid by, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.stock_package (tenant_id,company_id,id,package_code,warehouse_code,location_path_code,item_code,primary_qty,secondary_qty,parent_package_id,expiry_date,status,created_by) VALUES (@tenant,@company,@id,@pc,@wc,@lp,@ic,@pq,@sq,@pp,@ed,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("pc", d.PackageCode), new SqlParam("wc", d.WarehouseCode), new SqlParam("lp", d.LocationPathCode), new SqlParam("ic", d.ItemCode), new SqlParam("pq", pri, NpgsqlDbType.Numeric), new SqlParam("sq", sec, NpgsqlDbType.Numeric), SqlParam.Uuid("pp", d.ParentPackageId), d.ExpiryDate is null ? new SqlParam("ed", null, NpgsqlDbType.Date) : new SqlParam("ed", d.ExpiryDate.Value, NpgsqlDbType.Date), new SqlParam("st", d.Status), new SqlParam("by", by)));
    public async Task UpdatePackageStatusAsync(Guid id, string status, long version, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE inventory.stock_package SET status=@st,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", id), new SqlParam("ver", version), new SqlParam("st", status))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<PagedResult<ProductionHandoverDto>> ListHandoversAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync("SELECT id,handover_no,production_order_no,from_step_code,to_step_code,item_code,handover_qty,accepted_qty,status,handed_over_by,accepted_by,row_version,created_at FROM mfg.production_handover WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR handover_no ILIKE @q OR production_order_no ILIKE @q OR item_code ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadHo(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(12), r.GetGuid(0))), page, ct, P(page));
    public Task<ProductionHandoverDto?> GetHandoverAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,handover_no,production_order_no,from_step_code,to_step_code,item_code,handover_qty,accepted_qty,status,handed_over_by,accepted_by,row_version FROM mfg.production_handover WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadHo, ct, C(new SqlParam("id", id)));
    public Task InsertHandoverAsync(ProductionHandoverDto d, decimal qty, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO mfg.production_handover (tenant_id,company_id,id,handover_no,production_order_no,from_step_code,to_step_code,item_code,handover_qty,accepted_qty,status,handed_over_by) VALUES (@tenant,@company,@id,@hn,@po,@fs,@ts,@ic,@hq,0,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("hn", d.HandoverNo), new SqlParam("po", d.ProductionOrderNo), new SqlParam("fs", d.FromStepCode), new SqlParam("ts", d.ToStepCode), new SqlParam("ic", d.ItemCode), new SqlParam("hq", qty, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.HandedOverBy)));
    public async Task UpdateHandoverAsync(ProductionHandoverDto d, decimal acceptedQty, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE mfg.production_handover SET accepted_qty=@aq,status=@st,accepted_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("aq", acceptedQty, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.AcceptedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<PagedResult<ProductCostCalcDto>> ListCostCalcsAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync("SELECT id,calc_no,period_ym,item_code,output_qty,material_cost,labor_cost,overhead_cost,total_cost,unit_cost,status,created_by,approved_by,row_version,created_at FROM finance.product_cost_calc WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR calc_no ILIKE @q OR item_code ILIKE @q OR period_ym ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadCost(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(14), r.GetGuid(0))), page, ct, P(page));
    public Task<ProductCostCalcDto?> GetCostCalcAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,calc_no,period_ym,item_code,output_qty,material_cost,labor_cost,overhead_cost,total_cost,unit_cost,status,created_by,approved_by,row_version FROM finance.product_cost_calc WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadCost, ct, C(new SqlParam("id", id)));
    public Task InsertCostCalcAsync(ProductCostCalcDto d, decimal oq, decimal mat, decimal lab, decimal ovh, decimal tot, decimal unit, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.product_cost_calc (tenant_id,company_id,id,calc_no,period_ym,item_code,output_qty,material_cost,labor_cost,overhead_cost,total_cost,unit_cost,status,created_by) VALUES (@tenant,@company,@id,@cn,@ym,@ic,@oq,@mc,@lc,@oc,@tc,@uc,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("cn", d.CalcNo), new SqlParam("ym", d.PeriodYm), new SqlParam("ic", d.ItemCode), new SqlParam("oq", oq, NpgsqlDbType.Numeric), new SqlParam("mc", mat, NpgsqlDbType.Numeric), new SqlParam("lc", lab, NpgsqlDbType.Numeric), new SqlParam("oc", ovh, NpgsqlDbType.Numeric), new SqlParam("tc", tot, NpgsqlDbType.Numeric), new SqlParam("uc", unit, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateCostCalcAsync(ProductCostCalcDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.product_cost_calc SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<PagedResult<InvoiceClearingDto>> ListClearingsAsync(PageRequest page, CancellationToken ct)
        => db.QueryPageAsync("SELECT id,clearing_no,party_code,ar_invoice_ref,ap_invoice_ref,currency_code,clearing_amount,status,created_by,checked_by,approved_by,row_version,created_at FROM finance.invoice_clearing WHERE tenant_id=@tenant AND company_id=@company AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR clearing_no ILIKE @q OR party_code ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadClr(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(12), r.GetGuid(0))), page, ct, P(page));
    public Task<InvoiceClearingDto?> GetClearingAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,clearing_no,party_code,ar_invoice_ref,ap_invoice_ref,currency_code,clearing_amount,status,created_by,checked_by,approved_by,row_version FROM finance.invoice_clearing WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadClr, ct, C(new SqlParam("id", id)));
    public Task InsertClearingAsync(InvoiceClearingDto d, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.invoice_clearing (tenant_id,company_id,id,clearing_no,party_code,ar_invoice_ref,ap_invoice_ref,currency_code,clearing_amount,status,created_by) VALUES (@tenant,@company,@id,@cn,@pc,@ar,@ap,@cc,@ca,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("cn", d.ClearingNo), new SqlParam("pc", d.PartyCode), new SqlParam("ar", d.ArInvoiceRef), new SqlParam("ap", d.ApInvoiceRef), new SqlParam("cc", d.CurrencyCode), new SqlParam("ca", amt, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateClearingAsync(InvoiceClearingDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.invoice_clearing SET status=@st,checked_by=@cb,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("cb", d.CheckedBy), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<PagedResult<AttendanceSummaryDto>> ListAttendanceAsync(string? ym, PageRequest page, CancellationToken ct)
        => db.QueryPageAsync("SELECT id,employee_code,period_ym,standard_work_days,actual_work_days,overtime_hours,paid_leave_days,unpaid_leave_days,sick_leave_days,missing_punch_count,status,created_by,approved_by,row_version,created_at FROM hrm.attendance_summary WHERE tenant_id=@tenant AND company_id=@company AND (@ym::text IS NULL OR period_ym=@ym) AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR employee_code ILIKE @q OR period_ym ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadAtt(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(14), r.GetGuid(0))), page, ct, P(page, SqlParam.Text("ym", ym)));
    public Task<AttendanceSummaryDto?> GetAttendanceAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,employee_code,period_ym,standard_work_days,actual_work_days,overtime_hours,paid_leave_days,unpaid_leave_days,sick_leave_days,missing_punch_count,status,created_by,approved_by,row_version FROM hrm.attendance_summary WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadAtt, ct, C(new SqlParam("id", id)));
    public Task InsertAttendanceAsync(AttendanceSummaryDto d, decimal std, decimal act, decimal ot, decimal pl, decimal ul, decimal sl, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO hrm.attendance_summary (tenant_id,company_id,id,employee_code,period_ym,standard_work_days,actual_work_days,overtime_hours,paid_leave_days,unpaid_leave_days,sick_leave_days,missing_punch_count,status,created_by) VALUES (@tenant,@company,@id,@ec,@ym,@sd,@ad,@ot,@pl,@ul,@sl,@mp,@st,@by) ON CONFLICT (tenant_id,company_id,employee_code,period_ym) DO UPDATE SET actual_work_days=EXCLUDED.actual_work_days,overtime_hours=EXCLUDED.overtime_hours,paid_leave_days=EXCLUDED.paid_leave_days,unpaid_leave_days=EXCLUDED.unpaid_leave_days,sick_leave_days=EXCLUDED.sick_leave_days,missing_punch_count=EXCLUDED.missing_punch_count,status='draft',row_version=hrm.attendance_summary.row_version+1",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ec", d.EmployeeCode), new SqlParam("ym", d.PeriodYm), new SqlParam("sd", std, NpgsqlDbType.Numeric), new SqlParam("ad", act, NpgsqlDbType.Numeric), new SqlParam("ot", ot, NpgsqlDbType.Numeric), new SqlParam("pl", pl, NpgsqlDbType.Numeric), new SqlParam("ul", ul, NpgsqlDbType.Numeric), new SqlParam("sl", sl, NpgsqlDbType.Numeric), new SqlParam("mp", d.MissingPunchCount), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateAttendanceAsync(AttendanceSummaryDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE hrm.attendance_summary SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<PagedResult<Payroll3PSheetDto>> ListF3PAsync(string? ym, PageRequest page, CancellationToken ct)
        => db.QueryPageAsync("SELECT id,sheet_no,period_ym,employee_code,p3_group,p1_position_salary,p2_competency_salary,p3_performance_salary,total_3p_salary,calc_basis_summary,status,created_by,approved_by,row_version,created_at FROM payroll.f3p_calc_sheet WHERE tenant_id=@tenant AND company_id=@company AND (@ym::text IS NULL OR period_ym=@ym) AND (@c_ts::timestamptz IS NULL OR (created_at,id)<(@c_ts,@c_id)) AND (@q::text IS NULL OR sheet_no ILIKE @q OR employee_code ILIKE @q) ORDER BY created_at DESC, id DESC LIMIT @lim",
            r => (ReadF3P(r), KeysetCursor.EncodeTimeId(r.GetFieldValue<DateTimeOffset>(14), r.GetGuid(0))), page, ct, P(page, SqlParam.Text("ym", ym)));
    public Task<Payroll3PSheetDto?> GetF3PAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,sheet_no,period_ym,employee_code,p3_group,p1_position_salary,p2_competency_salary,p3_performance_salary,total_3p_salary,calc_basis_summary,status,created_by,approved_by,row_version FROM payroll.f3p_calc_sheet WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadF3P, ct, C(new SqlParam("id", id)));
    public Task InsertF3PAsync(Payroll3PSheetDto d, decimal p1, decimal p2, decimal p3, decimal tot, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payroll.f3p_calc_sheet (tenant_id,company_id,id,sheet_no,period_ym,employee_code,p3_group,p1_position_salary,p2_competency_salary,p3_performance_salary,total_3p_salary,calc_basis_summary,status,created_by) VALUES (@tenant,@company,@id,@sn,@ym,@ec,@pg,@p1,@p2,@p3,@tt,@bs,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sn", d.SheetNo), new SqlParam("ym", d.PeriodYm), new SqlParam("ec", d.EmployeeCode), new SqlParam("pg", d.P3Group), new SqlParam("p1", p1, NpgsqlDbType.Numeric), new SqlParam("p2", p2, NpgsqlDbType.Numeric), new SqlParam("p3", p3, NpgsqlDbType.Numeric), new SqlParam("tt", tot, NpgsqlDbType.Numeric), new SqlParam("bs", d.CalcBasisSummary), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateF3PAsync(Payroll3PSheetDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE payroll.f3p_calc_sheet SET status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static PoAssignmentDto ReadPo(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetGuid(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), r.GetBoolean(11), r.GetString(12), r.GetGuid(13), r.IsDBNull(14) ? null : r.GetGuid(14), r.IsDBNull(15) ? null : r.GetGuid(15), r.GetInt64(16));
    private static StockPackageDto ReadPkg(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.IsDBNull(7) ? null : r.GetGuid(7), r.IsDBNull(8) ? null : DateOnly.FromDateTime(r.GetDateTime(8)), r.GetString(9), r.GetInt64(10));
    private static ProductionHandoverDto ReadHo(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetString(8), r.GetGuid(9), r.IsDBNull(10) ? null : r.GetGuid(10), r.GetInt64(11));
    private static ProductCostCalcDto ReadCost(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), r.GetString(10), r.GetGuid(11), r.IsDBNull(12) ? null : r.GetGuid(12), r.GetInt64(13));
    private static InvoiceClearingDto ReadClr(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetGuid(8), r.IsDBNull(9) ? null : r.GetGuid(9), r.IsDBNull(10) ? null : r.GetGuid(10), r.GetInt64(11));
    private static AttendanceSummaryDto ReadAtt(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), DecimalText.Format(r.GetDecimal(3)), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetInt32(9), r.GetString(10), r.GetGuid(11), r.IsDBNull(12) ? null : r.GetGuid(12), r.GetInt64(13));
    private static Payroll3PSheetDto ReadF3P(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.GetString(10), r.GetGuid(11), r.IsDBNull(12) ? null : r.GetGuid(12), r.GetInt64(13));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
    private SqlParam[] P(PageRequest page, params SqlParam[] extra) { var (ts, id) = KeysetCursor.DecodeTimeId(page.Cursor); return C([SqlParam.Timestamp("c_ts", ts), SqlParam.Uuid("c_id", id), SqlParam.Text("q", page.SearchPrefixPattern), .. extra]); }
}

public static class VerpModulesInfrastructureModule
{
    public static IServiceCollection AddVerpModulesSuite(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, VerpModulesPermissionModule>();
        services.AddScoped<IVerpModulesStore, VerpModulesStore>();
        services.AddScoped<VerpModulesService>();
        return services;
    }
}
