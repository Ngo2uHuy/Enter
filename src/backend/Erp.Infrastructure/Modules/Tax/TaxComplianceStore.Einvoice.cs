using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.Tax;

public sealed partial class TaxComplianceStore
{
    private const string DocSel = "SELECT id, series_id, source_invoice_id, internal_request_ref, provider_invoice_no, tax_authority_code, payment_method, is_pos_cash_register, is_registered_asset, xml_schema_version, total_amount, vat_amount, status, locked_correction_method, signed_by, issued_by, row_version FROM tax.einvoice_document WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<EinvoiceDocumentDto>> ListEinvoicesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(DocSel + "ORDER BY created_at DESC LIMIT @lim", ReadDoc, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<EinvoiceDocumentDto?> GetEinvoiceAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(DocSel + "AND id = @id", ReadDoc, ct, C(new SqlParam("id", id)));
    public Task<EinvoiceDocumentDto?> FindEinvoiceByRequestRefAsync(string requestRef, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(DocSel + "AND internal_request_ref = @ref", ReadDoc, ct, C(new SqlParam("ref", requestRef)));
    public Task InsertEinvoiceAsync(EinvoiceDocumentDto d, decimal tot, decimal vat, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.einvoice_document (tenant_id, company_id, id, series_id, source_invoice_id, internal_request_ref, payment_method, is_pos_cash_register, is_registered_asset, xml_schema_version, total_amount, vat_amount, status, signed_by, issued_by) VALUES (@tenant, @company, @id, @sid, @inv, @ref, @pm, @pos, @reg, @xml, @tot, @vat, @st, @sb, @ib)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sid", d.SeriesId), new SqlParam("inv", d.SourceInvoiceId), new SqlParam("ref", d.InternalRequestRef), new SqlParam("pm", d.PaymentMethod), new SqlParam("pos", d.IsPosCashRegister), new SqlParam("reg", d.IsRegisteredAsset), new SqlParam("xml", d.XmlSchemaVersion), new SqlParam("tot", tot), new SqlParam("vat", vat), new SqlParam("st", d.Status), SqlParam.Uuid("sb", d.SignedBy), new SqlParam("ib", d.IssuedBy)));
    public async Task UpdateEinvoiceAsync(EinvoiceDocumentDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE tax.einvoice_document SET status = @st, provider_invoice_no = @pno, tax_authority_code = @tac, locked_correction_method = @lcm, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Text("pno", d.ProviderInvoiceNo), SqlParam.Text("tac", d.TaxAuthorityCode), SqlParam.Text("lcm", d.LockedCorrectionMethod))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private const string CorrSel = "SELECT id, original_document_id, correction_method, reason, delta_amount, notice_04ss_ref, status, proposed_by, approved_by, row_version FROM tax.einvoice_correction WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<EinvoiceCorrectionDto>> ListCorrectionsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(CorrSel + "ORDER BY created_at DESC LIMIT @lim", ReadCorr, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<EinvoiceCorrectionDto?> GetCorrectionAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(CorrSel + "AND id = @id", ReadCorr, ct, C(new SqlParam("id", id)));
    public Task InsertCorrectionAsync(EinvoiceCorrectionDto c, decimal delta, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.einvoice_correction (tenant_id, company_id, id, original_document_id, correction_method, reason, delta_amount, notice_04ss_ref, status, proposed_by) VALUES (@tenant, @company, @id, @oid, @cm, @rsn, @da, @nr, 'draft', @by)",
            ct, C(new SqlParam("id", c.Id), new SqlParam("oid", c.OriginalDocumentId), new SqlParam("cm", c.CorrectionMethod), new SqlParam("rsn", c.Reason), new SqlParam("da", delta), SqlParam.Text("nr", c.Notice04ssRef), new SqlParam("by", c.ProposedBy)));
    public async Task ApproveCorrectionAsync(EinvoiceCorrectionDto c, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE tax.einvoice_correction SET status = 'approved', approved_by = @by, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", c.Id), new SqlParam("ver", c.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static EinvoiceCorrectionDto ReadCorr(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetNullableString(5), r.GetString(6), r.GetGuid(7), r.GetNullableGuid(8), r.GetInt64(9));
    private static EinvoiceDocumentDto ReadDoc(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), r.GetNullableString(4), r.GetNullableString(5), r.GetString(6), r.GetBoolean(7), r.GetBoolean(8), r.GetString(9), DecimalText.Format(r.GetDecimal(10)), DecimalText.Format(r.GetDecimal(11)), r.GetString(12), r.GetNullableString(13), r.GetNullableGuid(14), r.GetGuid(15), r.GetInt64(16));
}
