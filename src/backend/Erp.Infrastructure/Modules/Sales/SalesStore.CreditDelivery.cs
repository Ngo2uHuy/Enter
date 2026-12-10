using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Sales;

public sealed partial class SalesStore
{
    private const string CcSel = "SELECT id, sales_order_id, customer_party_id, credit_limit, current_exposure, order_amount, has_overdue, status, override_reason, override_expires_at, checked_by, override_by, row_version FROM sales.credit_check WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<CreditCheckDto>> ListCreditChecksAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(CcSel + "ORDER BY created_at DESC LIMIT @lim", ReadCc, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CreditCheckDto?> GetCreditCheckAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(CcSel + "AND id = @id", ReadCc, ct, C(new SqlParam("id", id)));
    public Task InsertCreditCheckAsync(CreditCheckDto c, decimal lim, decimal exp, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO sales.credit_check (tenant_id, company_id, id, sales_order_id, customer_party_id, credit_limit, current_exposure, order_amount, has_overdue, status, checked_by) VALUES (@tenant, @company, @id, @so, @cu, @lim, @exp, @amt, @ov, @s, @by)",
            ct, C(new SqlParam("id", c.Id), new SqlParam("so", c.SalesOrderId), new SqlParam("cu", c.CustomerPartyId), new SqlParam("lim", lim), new SqlParam("exp", exp), new SqlParam("amt", amt), new SqlParam("ov", c.HasOverdue), new SqlParam("s", c.Status), new SqlParam("by", c.CheckedBy)));
    public async Task UpdateCreditCheckAsync(CreditCheckDto c, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE sales.credit_check SET status = @s, override_reason = @or, override_expires_at = @oe, override_by = @ob, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", c.Id), new SqlParam("ver", c.Version), new SqlParam("s", c.Status), new SqlParam("or", c.OverrideReason), new SqlParam("oe", c.OverrideExpiresAt, NpgsqlDbType.TimestampTz), new SqlParam("ob", c.OverrideBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private const string DelSel = "SELECT id, delivery_no, sales_order_id, warehouse_id, item_id, quantity, returned_qty, delivery_date, control_transferred, status, created_by, posted_by, row_version, sales_order_line_id FROM sales.sales_delivery WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<SalesDeliveryDto>> ListDeliveriesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(DelSel + "ORDER BY created_at DESC LIMIT @lim", ReadDel, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<SalesDeliveryDto?> GetDeliveryAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(DelSel + "AND id = @id", ReadDel, ct, C(new SqlParam("id", id)));
    public Task InsertDeliveryAsync(SalesDeliveryDto d, decimal qty, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO sales.sales_delivery (tenant_id, company_id, id, delivery_no, sales_order_id, warehouse_id, item_id, quantity, delivery_date, control_transferred, status, created_by, posted_by, sales_order_line_id) VALUES (@tenant, @company, @id, @no, @so, @wh, @it, @q, @dt, @ct, @s, @cb, @pb, @line)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("line", d.SalesOrderLineId, NpgsqlDbType.Uuid), new SqlParam("no", d.DeliveryNo), new SqlParam("so", d.SalesOrderId), new SqlParam("wh", d.WarehouseId), new SqlParam("it", d.ItemId), new SqlParam("q", qty), new SqlParam("dt", d.DeliveryDate, NpgsqlDbType.Date), new SqlParam("ct", d.ControlTransferred), new SqlParam("s", d.Status), new SqlParam("cb", d.CreatedBy), new SqlParam("pb", d.PostedBy, NpgsqlDbType.Uuid)));
    public async Task UpdateDeliveryAsync(SalesDeliveryDto d, decimal retQty, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE sales.sales_delivery SET returned_qty = @rq, status = @s, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("rq", retQty), new SqlParam("s", d.Status))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static CreditCheckDto ReadCc(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), DecimalText.Format(r.GetDecimal(3)), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetBoolean(6), r.GetString(7), r.GetNullableString(8), r.IsDBNull(9) ? null : r.GetFieldValue<DateTimeOffset>(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
    private static SalesDeliveryDto ReadDel(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), r.GetGuid(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetFieldValue<DateOnly>(7), r.GetBoolean(8), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12)) { SalesOrderLineId = r.GetNullableGuid(13) };
}
