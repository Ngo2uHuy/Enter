using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Purchasing;

public sealed partial class PurchasingStore
{
    private const string MatSel = "SELECT id, po_id, receipt_id, supplier_invoice_id, match_mode, po_amount, receipt_qty, invoice_qty, invoice_amount, qty_variance, price_variance, status, exception_reason, matched_by, approved_by, row_version, po_line_id, invoice_line_id, po_revision, receipt_version, is_current FROM purchasing.invoice_match WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<InvoiceMatchDto>> ListMatchesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(MatSel + "ORDER BY created_at DESC LIMIT @lim", ReadMat, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<InvoiceMatchDto?> GetMatchAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(MatSel + "AND id = @id", ReadMat, ct, C(new SqlParam("id", id)));
    public async Task InsertMatchAsync(InvoiceMatchDto m, decimal poAmt, decimal recQty, decimal invQty, decimal invAmt, decimal qv, decimal pv, CancellationToken ct)
    {
        await db.ExecuteAsync("UPDATE purchasing.invoice_match SET is_current=false, row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND supplier_invoice_id=@inv AND invoice_line_id IS NOT DISTINCT FROM @invoiceLine AND is_current", ct, C(new SqlParam("inv", m.SupplierInvoiceId), SqlParam.Uuid("invoiceLine", m.InvoiceLineId))).ConfigureAwait(false);
        await db.ExecuteAsync("INSERT INTO purchasing.invoice_match (tenant_id, company_id, id, po_id, receipt_id, supplier_invoice_id, match_mode, po_amount, receipt_qty, invoice_qty, invoice_amount, qty_variance, price_variance, status, exception_reason, matched_by, po_line_id, invoice_line_id, po_revision, receipt_version, is_current) VALUES (@tenant, @company, @id, @po, @gr, @inv, @md, @pa, @rq, @iq, @ia, @qv, @pv, @s, @er, @mb, @line, @invoiceLine, @poRevision, @receiptVersion, true)",
            ct, C(new SqlParam("id", m.Id), new SqlParam("po", m.PoId), new SqlParam("gr", m.ReceiptId, NpgsqlDbType.Uuid), new SqlParam("inv", m.SupplierInvoiceId), new SqlParam("md", m.MatchMode), new SqlParam("pa", poAmt), new SqlParam("rq", recQty), new SqlParam("iq", invQty), new SqlParam("ia", invAmt), new SqlParam("qv", qv), new SqlParam("pv", pv), new SqlParam("s", m.Status), new SqlParam("er", m.ExceptionReason), new SqlParam("mb", m.MatchedBy), new SqlParam("line", m.PoLineId, NpgsqlDbType.Uuid), SqlParam.Uuid("invoiceLine", m.InvoiceLineId), new SqlParam("poRevision", m.PoRevision, NpgsqlDbType.Bigint), new SqlParam("receiptVersion", m.ReceiptVersion, NpgsqlDbType.Bigint))).ConfigureAwait(false);
        await RefreshInvoiceMatchStatusAsync(m.SupplierInvoiceId, ct).ConfigureAwait(false);
    }
    public async Task UpdateMatchAsync(InvoiceMatchDto m, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE purchasing.invoice_match SET status = @s, exception_reason = @er, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", m.Id), new SqlParam("ver", m.Version), new SqlParam("s", m.Status), new SqlParam("er", m.ExceptionReason), new SqlParam("ab", m.ApprovedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
        await RefreshInvoiceMatchStatusAsync(m.SupplierInvoiceId, ct).ConfigureAwait(false);
    }

    private Task RefreshInvoiceMatchStatusAsync(Guid id, CancellationToken ct) => db.ExecuteAsync("UPDATE payables.supplier_invoice SET match_status=CASE WHEN payables.invoice_match_ready(@tenant,@company,@id) THEN 'matched' ELSE 'exception_hold' END, approved_by=NULL, state='draft', row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND state IN ('draft','submitted','approved')", ct, C(new SqlParam("id", id)));

    private const string RetSel = "SELECT id, return_no, receipt_id, warehouse_id, item_id, quantity, reason, status, created_by, approved_by, posted_by, row_version FROM purchasing.purchase_return WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<PurchaseReturnDto>> ListReturnsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(RetSel + "ORDER BY created_at DESC LIMIT @lim", ReadRet, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<PurchaseReturnDto?> GetReturnAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(RetSel + "AND id = @id", ReadRet, ct, C(new SqlParam("id", id)));
    public Task InsertReturnAsync(PurchaseReturnDto r, decimal qty, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO purchasing.purchase_return (tenant_id, company_id, id, return_no, receipt_id, warehouse_id, item_id, quantity, reason, status, created_by) VALUES (@tenant, @company, @id, @no, @gr, @wh, @it, @q, @rs, @s, @by)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("no", r.ReturnNo), new SqlParam("gr", r.ReceiptId), new SqlParam("wh", r.WarehouseId), new SqlParam("it", r.ItemId), new SqlParam("q", qty), new SqlParam("rs", r.Reason), new SqlParam("s", r.Status), new SqlParam("by", r.CreatedBy)));
    public async Task UpdateReturnAsync(PurchaseReturnDto r, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE purchasing.purchase_return SET status = @s, approved_by = @ab, posted_by = @pb, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("s", r.Status), new SqlParam("ab", r.ApprovedBy, NpgsqlDbType.Uuid), new SqlParam("pb", r.PostedBy, NpgsqlDbType.Uuid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static InvoiceMatchDto ReadMat(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetNullableGuid(2), r.GetGuid(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), r.GetString(11), r.GetNullableString(12), r.GetGuid(13), r.GetNullableGuid(14), r.GetInt64(15)) { PoLineId = r.GetNullableGuid(16), InvoiceLineId = r.GetNullableGuid(17), PoRevision = r.IsDBNull(18) ? null : r.GetInt64(18), ReceiptVersion = r.IsDBNull(19) ? null : r.GetInt64(19), IsCurrent = r.GetBoolean(20) };
    private static PurchaseReturnDto ReadRet(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetGuid(3), r.GetGuid(4), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetString(7), r.GetGuid(8), r.GetNullableGuid(9), r.GetNullableGuid(10), r.GetInt64(11));
}
