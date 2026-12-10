using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Payables.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Payables;

public sealed partial class ApStore
{
    private const string InbSel = "SELECT id, seller_tax_id, invoice_series, invoice_number, invoice_date, total_gross, vat_amount, payment_method, seller_mst_status, deductible_status, rule_version, source_portal, evidence_note, row_version FROM payables.inbound_invoice WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<ExpenseClaimDto>> ListExpenseClaimsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, advance_id, employee_user_id, claim_ref, claim_date, amount, tax_amount, currency_code, state, journal_id, created_by, approved_by, row_version FROM payables.expense_claim WHERE tenant_id = @tenant AND company_id = @company ORDER BY claim_date DESC LIMIT @lim",
            r => new ExpenseClaimDto(r.GetGuid(0), r.GetNullableGuid(1), r.GetGuid(2), r.GetString(3), r.GetFieldValue<DateOnly>(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetString(8), r.GetNullableGuid(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12)), ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertExpenseClaimAsync(ExpenseClaimDto c, decimal amt, decimal tax, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payables.expense_claim (tenant_id, company_id, id, advance_id, employee_user_id, claim_ref, claim_date, amount, tax_amount, currency_code, state, created_by) VALUES (@tenant, @company, @id, @aid, @eid, @ref, @dt, @amt, @tax, @cur, 'draft', @by)",
            ct, C(new SqlParam("id", c.Id), SqlParam.Uuid("aid", c.AdvanceId), new SqlParam("eid", c.EmployeeUserId), new SqlParam("ref", c.ClaimRef), new SqlParam("dt", c.ClaimDate, NpgsqlDbType.Date), new SqlParam("amt", amt), new SqlParam("tax", tax), new SqlParam("cur", c.CurrencyCode), new SqlParam("by", c.CreatedBy)));

    public async Task<IReadOnlyList<InboundInvoiceDto>> ListInboundInvoicesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(InbSel + "ORDER BY invoice_date DESC LIMIT @lim", ReadInb, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<InboundInvoiceDto?> GetInboundInvoiceAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(InbSel + "AND id = @id", ReadInb, ct, C(new SqlParam("id", id)));
    public async Task<decimal> SumSameSellerSameDayCashGrossAsync(string sellerTaxId, DateOnly date, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT coalesce(sum(total_gross), 0) FROM payables.inbound_invoice WHERE tenant_id = @tenant AND company_id = @company AND seller_tax_id = @mst AND invoice_date = @dt AND payment_method = 'cash'", r => r.GetDecimal(0), ct, C(new SqlParam("mst", sellerTaxId), new SqlParam("dt", date, NpgsqlDbType.Date))).ConfigureAwait(false);
    public Task InsertInboundInvoiceAsync(InboundInvoiceDto i, decimal gross, decimal vat, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payables.inbound_invoice (tenant_id, company_id, id, seller_tax_id, invoice_series, invoice_number, invoice_date, total_gross, vat_amount, payment_method, seller_mst_status, deductible_status, rule_version, source_portal, verified_at) VALUES (@tenant, @company, @id, @mst, @ser, @no, @dt, @g, @v, @pm, @ms, @ds, @rv, @sp, clock_timestamp())",
            ct, C(new SqlParam("id", i.Id), new SqlParam("mst", i.SellerTaxId), new SqlParam("ser", i.InvoiceSeries), new SqlParam("no", i.InvoiceNumber), new SqlParam("dt", i.InvoiceDate, NpgsqlDbType.Date), new SqlParam("g", gross), new SqlParam("v", vat), new SqlParam("pm", i.PaymentMethod), new SqlParam("ms", i.SellerMstStatus), new SqlParam("ds", i.DeductibleStatus), new SqlParam("rv", i.RuleVersion), new SqlParam("sp", i.SourcePortal)));
    public async Task UpdateInboundInvoiceAsync(InboundInvoiceDto i, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE payables.inbound_invoice SET deductible_status = @ds, evidence_note = @ev, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", i.Id), new SqlParam("ver", i.Version), new SqlParam("ds", i.DeductibleStatus), SqlParam.Text("ev", i.EvidenceNote))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static InboundInvoiceDto ReadInb(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetFieldValue<DateOnly>(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetString(8), r.GetString(9), r.GetString(10), r.GetString(11), r.IsDBNull(12) ? null : r.GetString(12), r.GetInt64(13));
}
