using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Sales;

public sealed partial class SalesStore
{
    private const string SoSel = "SELECT id, order_no, customer_party_id, item_id, quantity, delivered_qty, billed_qty, unit_price, discount_pct, tax_rate, total_amount, currency_code, order_date, is_consignment, revision_no, status, created_by, approved_by, row_version, last_amended_by FROM sales.sales_order WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<SalesOrderDto>> ListOrdersAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(SoSel + "ORDER BY created_at DESC LIMIT @lim", ReadSo, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public async Task<SalesOrderDto?> GetOrderAsync(Guid id, CancellationToken ct)
        => await WithLinesAsync(await db.QuerySingleOrDefaultAsync(SoSel + "AND id = @id", ReadSo, ct, C(new SqlParam("id", id))).ConfigureAwait(false), ct).ConfigureAwait(false);
    public async Task<SalesOrderDto?> LockOrderAsync(Guid id, CancellationToken ct)
        => await WithLinesAsync(await db.QuerySingleOrDefaultAsync(SoSel + "AND id = @id FOR UPDATE", ReadSo, ct, C(new SqlParam("id", id))).ConfigureAwait(false), ct).ConfigureAwait(false);
    public Task InsertOrderAsync(SalesOrderDto o, decimal qty, decimal pr, decimal disc, decimal tax, decimal tot, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO sales.sales_order (tenant_id, company_id, id, order_no, customer_party_id, item_id, quantity, unit_price, discount_pct, tax_rate, total_amount, currency_code, order_date, is_consignment, revision_no, status, created_by) VALUES (@tenant, @company, @id, @no, @cu, @it, @q, @pr, @d, @tx, @tot, @cur, @dt, @con, @rev, @s, @by)",
            ct, C(new SqlParam("id", o.Id), new SqlParam("no", o.OrderNo), new SqlParam("cu", o.CustomerPartyId), new SqlParam("it", o.ItemId), new SqlParam("q", qty), new SqlParam("pr", pr), new SqlParam("d", disc), new SqlParam("tx", tax), new SqlParam("tot", tot), new SqlParam("cur", o.CurrencyCode), new SqlParam("dt", o.OrderDate, NpgsqlDbType.Date), new SqlParam("con", o.IsConsignment), new SqlParam("rev", o.RevisionNo), new SqlParam("s", o.Status), new SqlParam("by", o.CreatedBy)));
    public async Task UpdateOrderAsync(SalesOrderDto o, decimal qty, decimal deliv, decimal billed, decimal pr, decimal disc, decimal tot, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE sales.sales_order SET item_id = @it, tax_rate = @tx, last_amended_by = @amender, quantity = @q, delivered_qty = @dq, billed_qty = @bq, unit_price = @pr, discount_pct = @d, total_amount = @tot, revision_no = @rev, status = @s, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", o.Id), new SqlParam("it", o.ItemId), new SqlParam("tx", D(o.TaxRate)), new SqlParam("amender", o.LastAmendedBy, NpgsqlDbType.Uuid), new SqlParam("ver", o.Version), new SqlParam("q", qty), new SqlParam("dq", deliv), new SqlParam("bq", billed), new SqlParam("pr", pr), new SqlParam("d", disc), new SqlParam("tot", tot), new SqlParam("rev", o.RevisionNo), new SqlParam("s", o.Status), new SqlParam("ab", o.ApprovedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static SalesOrderDto ReadSo(DbDataReader r) { var q = r.GetDecimal(4); var d = r.GetDecimal(5); return new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), DecimalText.Format(q), DecimalText.Format(d), DecimalText.Format(q - d), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), r.GetString(11), r.GetFieldValue<DateOnly>(12), r.GetBoolean(13), r.GetInt64(14), r.GetString(15), r.GetGuid(16), r.GetNullableGuid(17), r.GetInt64(18)) { LastAmendedBy = r.GetNullableGuid(19) }; }
}
