using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Sales;

public sealed partial class SalesStore
{
    private const string QtSel = "SELECT id, quote_no, customer_party_id, item_id, quantity, unit_price, discount_pct, tax_rate, total_amount, currency_code, valid_until, revision_no, status, created_by, approved_by, row_version FROM sales.sales_quote WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<SalesQuoteDto>> ListQuotesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(QtSel + "ORDER BY created_at DESC LIMIT @lim", ReadQt, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<SalesQuoteDto?> GetQuoteAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(QtSel + "AND id = @id", ReadQt, ct, C(new SqlParam("id", id)));
    public Task InsertQuoteAsync(SalesQuoteDto q, decimal qty, decimal pr, decimal disc, decimal tax, decimal tot, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO sales.sales_quote (tenant_id, company_id, id, quote_no, customer_party_id, item_id, quantity, unit_price, discount_pct, tax_rate, total_amount, currency_code, valid_until, revision_no, status, created_by) VALUES (@tenant, @company, @id, @no, @cu, @it, @q, @pr, @d, @tx, @tot, @cur, @vu, @rev, @s, @by)",
            ct, C(new SqlParam("id", q.Id), new SqlParam("no", q.QuoteNo), new SqlParam("cu", q.CustomerPartyId), new SqlParam("it", q.ItemId), new SqlParam("q", qty), new SqlParam("pr", pr), new SqlParam("d", disc), new SqlParam("tx", tax), new SqlParam("tot", tot), new SqlParam("cur", q.CurrencyCode), new SqlParam("vu", q.ValidUntil, NpgsqlDbType.Date), new SqlParam("rev", q.RevisionNo), new SqlParam("s", q.Status), new SqlParam("by", q.CreatedBy)));
    public async Task UpdateQuoteAsync(SalesQuoteDto q, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE sales.sales_quote SET status = @s, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", q.Id), new SqlParam("ver", q.Version), new SqlParam("s", q.Status), new SqlParam("ab", q.ApprovedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static SalesQuoteDto ReadQt(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.GetFieldValue<DateOnly>(10), r.GetInt64(11), r.GetString(12), r.GetGuid(13), r.GetNullableGuid(14), r.GetInt64(15));
}
