using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Tax;

public sealed partial class TaxComplianceStore
{
    private const string RetSel = "SELECT id, return_kind, tax_period_key, schema_version, payable_amount, payload_json::text, status, filing_confirmation_no, filed_at, prepared_by, approved_by, row_version FROM tax.tax_return WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<TaxReturnDto>> ListReturnsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(RetSel + "ORDER BY created_at DESC LIMIT @lim", ReadRet, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<TaxReturnDto?> GetReturnAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(RetSel + "AND id = @id", ReadRet, ct, C(new SqlParam("id", id)));
    public Task InsertReturnAsync(TaxReturnDto r, decimal payable, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.tax_return (tenant_id, company_id, id, return_kind, tax_period_key, schema_version, payable_amount, payload_json, status, prepared_by) VALUES (@tenant, @company, @id, @rk, @pk, @sv, @pay, @pj, 'draft', @by)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("rk", r.ReturnKind), new SqlParam("pk", r.TaxPeriodKey), new SqlParam("sv", r.SchemaVersion), new SqlParam("pay", payable), SqlParam.Json("pj", r.PayloadJson), new SqlParam("by", r.PreparedBy)));
    public async Task UpdateReturnAsync(TaxReturnDto r, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE tax.tax_return SET status = @st, filing_confirmation_no = @fc, filed_at = @fa, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("st", r.Status), SqlParam.Text("fc", r.FilingConfirmationNo), SqlParam.Timestamp("fa", r.FiledAt), SqlParam.Uuid("ab", r.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<WithholdingFactDto>> ListWithholdingsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, kind, party_ref, tax_date, gross_amount, tax_rate, withheld_amount, currency_code, rule_version, status, row_version FROM tax.withholding_fact WHERE tenant_id = @tenant AND company_id = @company ORDER BY tax_date DESC LIMIT @lim",
            r => new WithholdingFactDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetFieldValue<DateOnly>(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetString(8), r.GetString(9), r.GetInt64(10)), ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertWithholdingAsync(WithholdingFactDto w, decimal gross, decimal rate, decimal withheld, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.withholding_fact (tenant_id, company_id, id, kind, party_ref, tax_date, gross_amount, tax_rate, withheld_amount, currency_code, rule_version, status, created_by) VALUES (@tenant, @company, @id, @k, @pr, @dt, @ga, @tr, @wa, @cur, @rv, 'calculated', @by)",
            ct, C(new SqlParam("id", w.Id), new SqlParam("k", w.Kind), new SqlParam("pr", w.PartyRef), new SqlParam("dt", w.TaxDate, NpgsqlDbType.Date), new SqlParam("ga", gross), new SqlParam("tr", rate), new SqlParam("wa", withheld), new SqlParam("cur", w.CurrencyCode), new SqlParam("rv", w.RuleVersion), new SqlParam("by", scopes.Current.RequiredUser.Value)));

    private static TaxReturnDto ReadRet(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetString(6), r.GetNullableString(7), r.GetNullableTimestamp(8), r.GetGuid(9), r.GetNullableGuid(10), r.GetInt64(11));
}