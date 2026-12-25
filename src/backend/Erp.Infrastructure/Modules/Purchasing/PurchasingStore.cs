using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Purchasing.Application;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Purchasing;

public sealed partial class PurchasingStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IPurchasingStore
{
    private const string ReqSel = "SELECT id, requisition_no, cost_center_code, item_id, quantity, estimated_amount, currency_code, reason, status, created_by, approved_by, row_version FROM purchasing.purchase_requisition WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<PurchaseRequisitionDto>> ListRequisitionsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(ReqSel + "ORDER BY created_at DESC LIMIT @lim", ReadReq, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<PurchaseRequisitionDto?> GetRequisitionAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(ReqSel + "AND id = @id", ReadReq, ct, C(new SqlParam("id", id)));
    public Task InsertRequisitionAsync(PurchaseRequisitionDto r, decimal qty, decimal est, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO purchasing.purchase_requisition (tenant_id, company_id, id, requisition_no, cost_center_code, item_id, quantity, estimated_amount, currency_code, reason, status, created_by) VALUES (@tenant, @company, @id, @no, @cc, @it, @q, @est, @cur, @rs, @s, @by)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("no", r.RequisitionNo), new SqlParam("cc", r.CostCenterCode), new SqlParam("it", r.ItemId), new SqlParam("q", qty), new SqlParam("est", est), new SqlParam("cur", r.CurrencyCode), new SqlParam("rs", r.Reason), new SqlParam("s", r.Status), new SqlParam("by", r.CreatedBy)));
    public async Task UpdateRequisitionAsync(PurchaseRequisitionDto r, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE purchasing.purchase_requisition SET status = @s, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("s", r.Status), new SqlParam("ab", r.ApprovedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static PurchaseRequisitionDto ReadReq(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetGuid(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetString(7), r.GetString(8), r.GetGuid(9), r.GetNullableGuid(10), r.GetInt64(11));
}

public static class PurchasingInfrastructureModule
{
    public static IServiceCollection AddPurchasingModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, PurchasingPermissionModule>();
        services.AddScoped<IPurchasingStore, PurchasingStore>();
        services.AddScoped<PurchaseRequisitionService>();
        services.AddScoped<PurchaseOrderService>();
        services.AddScoped<GoodsReceiptService>();
        services.AddScoped<ServiceAcceptanceService>();
        services.AddScoped<PurchaseInvoiceMatchService>();
        services.AddScoped<PurchaseReturnService>();
        return services;
    }
}
