using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Tax.Application;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Tax;

public sealed partial class TaxComplianceStore(ErpDbContext db, IExecutionScopeAccessor scopes) : ITaxComplianceStore
{
    public async Task<IReadOnlyList<VatFactDto>> ListVatFactsAsync(string? periodKey, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, direction, source_type, source_id, tax_code, tax_date, tax_period_key, net_amount, tax_amount, recoverable, currency_code FROM tax.vat_fact WHERE tenant_id = @tenant AND company_id = @company AND (@pk::text IS NULL OR tax_period_key = @pk) ORDER BY tax_date DESC LIMIT @lim",
            r => new VatFactDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetGuid(3), r.GetString(4), r.GetFieldValue<DateOnly>(5), r.GetString(6), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetBoolean(9), r.GetString(10)), ct, C(SqlParam.Text("pk", periodKey), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertVatFactAsync(VatFactDto f, decimal net, decimal tax, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.vat_fact (tenant_id, company_id, id, direction, source_type, source_id, tax_code, tax_date, tax_period_key, net_amount, tax_amount, recoverable, currency_code) VALUES (@tenant, @company, @id, @dir, @st, @sid, @tc, @dt, @pk, @net, @tax, @rec, @cur)",
            ct, C(new SqlParam("id", f.Id), new SqlParam("dir", f.Direction), new SqlParam("st", f.SourceType), new SqlParam("sid", f.SourceId), new SqlParam("tc", f.TaxCode), new SqlParam("dt", f.TaxDate, NpgsqlDbType.Date), new SqlParam("pk", f.TaxPeriodKey), new SqlParam("net", net), new SqlParam("tax", tax), new SqlParam("rec", f.Recoverable), new SqlParam("cur", f.CurrencyCode)));

    private const string SerSel = "SELECT id, provider_code, form_code, series_code, has_tax_authority_code, is_pos_cash_register, xml_schema_version, numbering_owner, effective_from, status, created_by, approved_by, row_version FROM tax.einvoice_series WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<EinvoiceSeriesDto>> ListSeriesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(SerSel + "ORDER BY created_at DESC LIMIT @lim", ReadSer, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<EinvoiceSeriesDto?> GetSeriesAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(SerSel + "AND id = @id", ReadSer, ct, C(new SqlParam("id", id)));
    public Task InsertSeriesAsync(EinvoiceSeriesDto s, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.einvoice_series (tenant_id, company_id, id, provider_code, form_code, series_code, has_tax_authority_code, is_pos_cash_register, xml_schema_version, numbering_owner, effective_from, status, created_by) VALUES (@tenant, @company, @id, @pc, @fc, @sc, @hc, @pos, @xml, @own, @ef, 'draft', @by)",
            ct, C(new SqlParam("id", s.Id), new SqlParam("pc", s.ProviderCode), new SqlParam("fc", s.FormCode), new SqlParam("sc", s.SeriesCode), new SqlParam("hc", s.HasTaxAuthorityCode), new SqlParam("pos", s.IsPosCashRegister), new SqlParam("xml", s.XmlSchemaVersion), new SqlParam("own", s.NumberingOwner), new SqlParam("ef", s.EffectiveFrom, NpgsqlDbType.Date), new SqlParam("by", s.CreatedBy)));
    public async Task ActivateSeriesAsync(EinvoiceSeriesDto s, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE tax.einvoice_series SET status = 'active', approved_by = @by, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", s.Id), new SqlParam("ver", s.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static EinvoiceSeriesDto ReadSer(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetBoolean(4), r.GetBoolean(5), r.GetString(6), r.GetString(7), r.GetFieldValue<DateOnly>(8), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
}
