using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Sales.Application;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Sales;

public sealed partial class SalesStore(ErpDbContext db, IExecutionScopeAccessor scopes) : ISalesStore
{
    private const string PlSel = "SELECT id, code, name, item_id, unit_price, max_discount_pct, currency_code, effective_from, effective_to, status, created_by, approved_by, row_version FROM sales.price_list WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<PriceListDto>> ListPriceListsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(PlSel + "ORDER BY code LIMIT @lim", ReadPl, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<PriceListDto?> GetPriceListAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(PlSel + "AND id = @id", ReadPl, ct, C(new SqlParam("id", id)));
    public Task InsertPriceListAsync(PriceListDto p, decimal pr, decimal md, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO sales.price_list (tenant_id, company_id, id, code, name, item_id, unit_price, max_discount_pct, currency_code, effective_from, effective_to, status, created_by) VALUES (@tenant, @company, @id, @c, @n, @it, @pr, @md, @cur, @ef, @et, 'draft', @by)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("c", p.Code), new SqlParam("n", p.Name), new SqlParam("it", p.ItemId), new SqlParam("pr", pr), new SqlParam("md", md), new SqlParam("cur", p.CurrencyCode), new SqlParam("ef", p.EffectiveFrom, NpgsqlDbType.Date), new SqlParam("et", p.EffectiveTo, NpgsqlDbType.Date), new SqlParam("by", p.CreatedBy)));
    public async Task ActivatePriceListAsync(PriceListDto p, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE sales.price_list SET status = 'active', approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("ab", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static PriceListDto ReadPl(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetGuid(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetFieldValue<DateOnly>(7), r.IsDBNull(8) ? null : r.GetFieldValue<DateOnly>(8), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
}

public static class SalesInfrastructureModule
{
    public static IServiceCollection AddSalesModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, SalesPermissionModule>();
        services.AddScoped<ISalesStore, SalesStore>();
        services.AddScoped<SalesPriceListService>();
        services.AddScoped<SalesQuoteService>();
        services.AddScoped<SalesOrderService>();
        services.AddScoped<SalesCreditService>();
        services.AddScoped<SalesDeliveryService>();
        services.AddScoped<SalesInvoiceRequestService>();
        services.AddScoped<SalesReturnService>();
        return services;
    }
}
