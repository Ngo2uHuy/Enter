using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.Tax;

public sealed partial class TaxComplianceStore
{
    private const string FctSel = "SELECT id, contractor_name, contract_mode, contract_amount, vat_rate, cit_rate, fct_vat_amount, fct_cit_amount, currency_code, status, created_by, approved_by, row_version FROM tax.fct_record WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<FctRecordDto>> ListFctAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(FctSel + "ORDER BY created_at DESC LIMIT @lim", ReadFct, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<FctRecordDto?> GetFctAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(FctSel + "AND id = @id", ReadFct, ct, C(new SqlParam("id", id)));
    public Task InsertFctAsync(FctRecordDto f, decimal amt, decimal vr, decimal cr, decimal fv, decimal fc, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.fct_record (tenant_id, company_id, id, contractor_name, contract_mode, contract_amount, vat_rate, cit_rate, fct_vat_amount, fct_cit_amount, currency_code, status, created_by) VALUES (@tenant, @company, @id, @cn, @cm, @ca, @vr, @cr, @fv, @fc, @cur, 'calculated', @by)",
            ct, C(new SqlParam("id", f.Id), new SqlParam("cn", f.ContractorName), new SqlParam("cm", f.ContractMode), new SqlParam("ca", amt), new SqlParam("vr", vr), new SqlParam("cr", cr), new SqlParam("fv", fv), new SqlParam("fc", fc), new SqlParam("cur", f.CurrencyCode), new SqlParam("by", f.CreatedBy)));
    public async Task ApproveFctAsync(FctRecordDto f, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE tax.fct_record SET status = 'approved', approved_by = @by, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", f.Id), new SqlParam("ver", f.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<PitCertificateDto>> ListPitCertificatesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, certificate_no, recipient_name, recipient_tax_id, tax_period_key, taxable_income, pit_withheld, policy_version, status, row_version FROM tax.pit_certificate WHERE tenant_id = @tenant AND company_id = @company ORDER BY issued_at DESC LIMIT @lim",
            r => new PitCertificateDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetString(8), r.GetInt64(9)), ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertPitCertificateAsync(PitCertificateDto p, decimal taxable, decimal withheld, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.pit_certificate (tenant_id, company_id, id, certificate_no, recipient_name, recipient_tax_id, tax_period_key, taxable_income, pit_withheld, policy_version, status, issued_by) VALUES (@tenant, @company, @id, @no, @rn, @rt, @pk, @ti, @pw, @pv, 'issued', @by)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("no", p.CertificateNo), new SqlParam("rn", p.RecipientName), new SqlParam("rt", p.RecipientTaxId), new SqlParam("pk", p.TaxPeriodKey), new SqlParam("ti", taxable), new SqlParam("pw", withheld), new SqlParam("pv", p.PolicyVersion), new SqlParam("by", scopes.Current.RequiredUser.Value)));

    private static FctRecordDto ReadFct(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), DecimalText.Format(r.GetDecimal(3)), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), r.GetString(8), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
}