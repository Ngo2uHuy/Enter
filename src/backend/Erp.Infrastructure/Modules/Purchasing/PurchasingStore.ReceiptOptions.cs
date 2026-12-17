using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Purchasing;

public sealed partial class PurchasingStore
{
    public async Task<IReadOnlyList<PurchaseOrderDto>> ListReceivableOrdersAsync(string search, int limit, CancellationToken ct)
        => await WithOrderLinesAsync(await db.QueryAsync(PoSel + """
            AND status IN ('approved', 'partially_received') AND approved_by IS NOT NULL AND created_by <> @actor
            AND (@search = '' OR strpos(lower(po_no), lower(@search)) > 0)
            ORDER BY created_at DESC, id LIMIT @limit
            """, ReadPo, ct, C(new SqlParam("actor", scopes.Current.RequiredUser.Value),
                new SqlParam("search", search), new SqlParam("limit", limit))).ConfigureAwait(false), ct).ConfigureAwait(false);

    public async Task<ReceiptOptionsDto?> GetReceiptOptionsAsync(Guid poId, bool lockPolicy, CancellationToken ct, Guid? poLineId = null)
        => (await GetReceiptOptionsBatchAsync(poId, new[] { poLineId }, lockPolicy, ct).ConfigureAwait(false)).FirstOrDefault();

    public async Task<IReadOnlyList<ReceiptOptionsDto>> GetReceiptOptionsBatchAsync(Guid poId, IReadOnlyList<Guid?> lineIds, bool lockPolicy, CancellationToken ct, bool skipUnavailable = false)
    {
        var po = await GetOrderAsync(poId, ct).ConfigureAwait(false);
        if (po is null) return [];
        if (lineIds.Count is < 1 or > 100) throw InvalidUom("1..100 source lines required.");
        var sources = lineIds.Select(id => PurchasingMath.ResolveOrderLine(po, id)).ToArray();
        var items = sources.Select(l => l?.ItemId ?? po.ItemId).Distinct().Order().ToArray();
        // Valid selections have <=100 items and <=100 conversions/item. An overflow fails below; never truncate a valid policy set.
        if (lockPolicy)
            await db.QueryAsync("""
                SELECT id FROM master.item_uom_conversion WHERE tenant_id = @tenant AND item_id = ANY(@items) AND status = 'active'
                ORDER BY item_id, id LIMIT 10100 FOR SHARE
                """, r => r.GetGuid(0), ct, C(new SqlParam("items", items, NpgsqlDbType.Array | NpgsqlDbType.Uuid))).ConfigureAwait(false);
        const string select = """
            WITH eligible AS (
                SELECT i.id AS item_id, i.base_uom_id AS uom_id, 1::numeric AS factor, 0::bigint AS conversion_version
                FROM master.item i WHERE i.tenant_id = @tenant AND i.id = ANY(@items)
                UNION ALL
                SELECT i.id, cv.from_uom_id, cv.factor, cv.row_version
                FROM master.item i JOIN master.item_uom_conversion cv ON cv.tenant_id = i.tenant_id AND cv.item_id = i.id
                    AND cv.to_uom_id = i.base_uom_id AND cv.status = 'active'
                WHERE i.tenant_id = @tenant AND i.id = ANY(@items)
            )
            SELECT i.id, i.sku, i.name, c.minor_unit, u.id, u.code, b.id, b.code, e.factor,
                u.decimal_precision, b.decimal_precision, i.row_version, u.row_version, b.row_version, e.conversion_version
            FROM eligible e JOIN master.item i ON i.tenant_id = @tenant AND i.id = e.item_id AND i.status = 'active' AND i.item_type <> 'service'
            JOIN master.uom b ON b.tenant_id = i.tenant_id AND b.id = i.base_uom_id AND b.status = 'active'
            JOIN master.uom u ON u.tenant_id = i.tenant_id AND u.id = e.uom_id AND u.status = 'active'
            JOIN platform.currency c ON c.code = @currency AND c.active
            ORDER BY i.id, u.id LIMIT 10100
            """;
        var parameters = C(new SqlParam("items", items, NpgsqlDbType.Array | NpgsqlDbType.Uuid), new SqlParam("currency", po.CurrencyCode));
        var rows = lockPolicy
            ? await db.QueryAsync(select + " FOR SHARE OF i, b, u, c", ReadReceiptOption, ct, parameters).ConfigureAwait(false)
            : await db.QueryAsync(select, ReadReceiptOption, ct, parameters).ConfigureAwait(false);
        var grouped = rows.ToLookup(r => r.ItemId);
        var result = new List<ReceiptOptionsDto>(sources.Length);
        foreach (var source in sources)
        {
            var options = grouped[source?.ItemId ?? po.ItemId].ToArray();
            if (options.Length == 0)
            {
                if (skipUnavailable) continue;
                throw new ErpException(PlatformErrors.NotFound("receivable item/UOM"));
            }
            if (options.Length > 100) throw InvalidUom("At most 100 receipt UOMs per item.");
            result.Add(new(po, options[0].Code, options[0].Name, options[0].MinorUnit, options.Select(r => r.Uom).ToArray()) { Line = source });
        }
        return result;
    }

    private static (Guid ItemId, string Code, string Name, int MinorUnit, ReceiptUomOption Uom) ReadReceiptOption(DbDataReader r)
        => (r.GetGuid(0), r.GetString(1), r.GetString(2), (int)r.GetInt64(3),
            new(r.GetGuid(4), r.GetString(5), r.GetGuid(6), r.GetString(7), DecimalText.Format(r.GetDecimal(8)),
                (int)r.GetInt64(9), (int)r.GetInt64(10), $"{r.GetInt64(11)}/{r.GetInt64(12)}/{r.GetInt64(13)}/{r.GetInt64(14)}/{r.GetInt64(3)}"));
    private static ErpException InvalidUom(string message) => new(PlatformErrors.InvalidField("uomId", "pur.input.invalid", message));
}
