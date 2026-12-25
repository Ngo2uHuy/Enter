using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.ProjectServiceRetail.Application;
using Erp.Core.Modules.ProjectServiceRetail.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.ProjectServiceRetail;

public sealed class ProjectServiceRetailStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IProjectServiceRetailStore
{
    public async Task<IReadOnlyList<ProjectHeaderDto>> ListProjectsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,project_code,name,billing_model,baseline_budget,actual_cost,billed_amount,retention_percent,status,created_by,approved_by,row_version FROM project.project_header WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadPrj, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<ProjectHeaderDto?> GetProjectAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,project_code,name,billing_model,baseline_budget,actual_cost,billed_amount,retention_percent,status,created_by,approved_by,row_version FROM project.project_header WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadPrj, ct, C(new SqlParam("id", id)));
    public Task InsertProjectAsync(ProjectHeaderDto d, decimal budget, decimal retention, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO project.project_header (tenant_id,company_id,id,project_code,name,billing_model,baseline_budget,retention_percent,status,created_by) VALUES (@tenant,@company,@id,@pc,@nm,@bm,@bb,@rp,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("pc", d.ProjectCode), new SqlParam("nm", d.Name), new SqlParam("bm", d.BillingModel), new SqlParam("bb", budget, NpgsqlDbType.Numeric), new SqlParam("rp", retention, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateProjectAsync(ProjectHeaderDto d, decimal actualCost, decimal billed, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE project.project_header SET actual_cost=@ac,billed_amount=@ba,status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("ac", actualCost, NpgsqlDbType.Numeric), new SqlParam("ba", billed, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ServiceTicketDto>> ListTicketsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,ticket_no,installed_asset_code,entitlement_kind,severity,sla_minutes,assigned_technician_id,billable_amount,status,row_version FROM service.service_ticket WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            r => new ServiceTicketDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5), r.IsDBNull(6) ? null : r.GetGuid(6), DecimalText.Format(r.GetDecimal(7)), r.GetString(8), r.GetInt64(9)), ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertTicketAsync(ServiceTicketDto d, decimal billable, Guid createdBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO service.service_ticket (tenant_id,company_id,id,ticket_no,installed_asset_code,entitlement_kind,severity,sla_minutes,assigned_technician_id,billable_amount,status,created_by) VALUES (@tenant,@company,@id,@tn,@ac,@ek,@sv,@sm,@at,@ba,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("tn", d.TicketNo), new SqlParam("ac", d.InstalledAssetCode), new SqlParam("ek", d.EntitlementKind), new SqlParam("sv", d.Severity), new SqlParam("sm", d.SlaMinutes), SqlParam.Uuid("at", d.AssignedTechnicianId), new SqlParam("ba", billable, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", createdBy)));

    public async Task<IReadOnlyList<PosShiftDto>> ListShiftsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,store_code,register_code,shift_no,cashier_user_id,opening_float,expected_cash,counted_cash,variance_amount,status,approved_by,row_version FROM retail.pos_shift WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadShift, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<bool> HasOpenShiftAsync(string storeCode, string registerCode, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT EXISTS(SELECT 1 FROM retail.pos_shift WHERE tenant_id=@tenant AND company_id=@company AND store_code=@sc AND register_code=@rc AND status='open')",
            r => r.GetBoolean(0), ct, C(new SqlParam("sc", storeCode), new SqlParam("rc", registerCode)));
    public Task<PosShiftDto?> GetShiftAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,store_code,register_code,shift_no,cashier_user_id,opening_float,expected_cash,counted_cash,variance_amount,status,approved_by,row_version FROM retail.pos_shift WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadShift, ct, C(new SqlParam("id", id)));
    public Task InsertShiftAsync(PosShiftDto d, decimal openingFloat, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO retail.pos_shift (tenant_id,company_id,id,store_code,register_code,shift_no,cashier_user_id,opening_float,expected_cash,status) VALUES (@tenant,@company,@id,@sc,@rc,@sn,@cu,@of,@of,@st)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sc", d.StoreCode), new SqlParam("rc", d.RegisterCode), new SqlParam("sn", d.ShiftNo), new SqlParam("cu", d.CashierUserId), new SqlParam("of", openingFloat, NpgsqlDbType.Numeric), new SqlParam("st", d.Status)));
    public async Task UpdateShiftAsync(PosShiftDto d, decimal expected, decimal? counted, decimal variance, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE retail.pos_shift SET expected_cash=@ec,counted_cash=@cc,variance_amount=@va,status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("ec", expected, NpgsqlDbType.Numeric), counted is null ? new SqlParam("cc", null, NpgsqlDbType.Numeric) : new SqlParam("cc", counted.Value, NpgsqlDbType.Numeric), new SqlParam("va", variance, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task<PosSaleDto?> GetSaleAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,shift_id,receipt_no,offline_sync_key,amount_due,tender_total,refunded_amount,status,row_version FROM retail.pos_sale WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadSale, ct, C(new SqlParam("id", id)));
    public Task<PosSaleDto?> FindSaleByOfflineKeyAsync(string key, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,shift_id,receipt_no,offline_sync_key,amount_due,tender_total,refunded_amount,status,row_version FROM retail.pos_sale WHERE tenant_id=@tenant AND company_id=@company AND offline_sync_key=@k LIMIT 1",
            ReadSale, ct, C(new SqlParam("k", key)));
    public Task InsertSaleAsync(PosSaleDto d, decimal amountDue, decimal tenderTotal, Guid createdBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO retail.pos_sale (tenant_id,company_id,id,shift_id,receipt_no,offline_sync_key,amount_due,tender_total,refunded_amount,status,created_by) VALUES (@tenant,@company,@id,@si,@rn,@ok,@ad,@tt,0,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("si", d.ShiftId), new SqlParam("rn", d.ReceiptNo), SqlParam.Text("ok", d.OfflineSyncKey), new SqlParam("ad", amountDue, NpgsqlDbType.Numeric), new SqlParam("tt", tenderTotal, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("by", createdBy)));
    public async Task UpdateSaleRefundAsync(PosSaleDto d, decimal refunded, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE retail.pos_sale SET refunded_amount=@rf,status=@st,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("rf", refunded, NpgsqlDbType.Numeric), new SqlParam("st", d.Status))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static ProjectHeaderDto ReadPrj(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetString(8), r.GetGuid(9), r.IsDBNull(10) ? null : r.GetGuid(10), r.GetInt64(11));
    private static PosShiftDto ReadShift(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetGuid(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.IsDBNull(7) ? null : DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.IsDBNull(10) ? null : r.GetGuid(10), r.GetInt64(11));
    private static PosSaleDto ReadSale(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetInt64(8));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
}

public static class ProjectServiceRetailInfrastructureModule
{
    public static IServiceCollection AddProjectServiceRetailModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, ProjectServiceRetailPermissionModule>();
        services.AddScoped<IProjectServiceRetailStore, ProjectServiceRetailStore>();
        services.AddScoped<ProjectServiceRetailService>();
        return services;
    }
}
