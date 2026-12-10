using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Sales;

public sealed partial class SalesStore
{
    private const string IrSel = "SELECT id, request_ref, sales_order_id, delivery_id, billable_qty, billable_amount, currency_code, status, created_by, row_version, sales_order_line_id FROM sales.invoice_request WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<InvoiceRequestDto>> ListInvoiceRequestsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(IrSel + "ORDER BY created_at DESC LIMIT @lim", ReadIr, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<InvoiceRequestDto?> FindInvoiceRequestByRefAsync(string r, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(IrSel + "AND request_ref = @rr", ReadIr, ct, C(new SqlParam("rr", r)));
    public Task InsertInvoiceRequestAsync(InvoiceRequestDto r, decimal qty, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO sales.invoice_request (tenant_id, company_id, id, request_ref, sales_order_id, delivery_id, billable_qty, billable_amount, currency_code, status, created_by, sales_order_line_id) VALUES (@tenant, @company, @id, @rr, @so, @del, @q, @a, @cur, @s, @by, @line)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("line", r.SalesOrderLineId, NpgsqlDbType.Uuid), new SqlParam("rr", r.RequestRef), new SqlParam("so", r.SalesOrderId), new SqlParam("del", r.DeliveryId, NpgsqlDbType.Uuid), new SqlParam("q", qty), new SqlParam("a", amt), new SqlParam("cur", r.CurrencyCode), new SqlParam("s", r.Status), new SqlParam("by", r.CreatedBy)));

    private const string RetSel = "SELECT id, return_no, delivery_id, warehouse_id, item_id, quantity, reason, status, created_by, approved_by, posted_by, row_version FROM sales.sales_return WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<SalesReturnDto>> ListReturnsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(RetSel + "ORDER BY created_at DESC LIMIT @lim", ReadRet, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<SalesReturnDto?> GetReturnAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(RetSel + "AND id = @id", ReadRet, ct, C(new SqlParam("id", id)));
    public Task InsertReturnAsync(SalesReturnDto r, decimal qty, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO sales.sales_return (tenant_id, company_id, id, return_no, delivery_id, warehouse_id, item_id, quantity, reason, status, created_by) VALUES (@tenant, @company, @id, @no, @del, @wh, @it, @q, @rs, @s, @by)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("no", r.ReturnNo), new SqlParam("del", r.DeliveryId), new SqlParam("wh", r.WarehouseId), new SqlParam("it", r.ItemId), new SqlParam("q", qty), new SqlParam("rs", r.Reason), new SqlParam("s", r.Status), new SqlParam("by", r.CreatedBy)));
    public async Task UpdateReturnAsync(SalesReturnDto r, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE sales.sales_return SET status = @s, approved_by = @ab, posted_by = @pb, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("s", r.Status), new SqlParam("ab", r.ApprovedBy, NpgsqlDbType.Uuid), new SqlParam("pb", r.PostedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static InvoiceRequestDto ReadIr(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetNullableGuid(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetString(7), r.GetGuid(8), r.GetInt64(9)) { SalesOrderLineId = r.GetNullableGuid(10) };
    private static SalesReturnDto ReadRet(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), r.GetGuid(4), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetString(7), r.GetGuid(8), r.GetNullableGuid(9), r.GetNullableGuid(10), r.GetInt64(11));
}
