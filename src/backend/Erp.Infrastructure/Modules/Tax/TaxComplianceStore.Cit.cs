using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.Tax;

public sealed partial class TaxComplianceStore
{
    private const string CitSel = "SELECT id, fiscal_year, period_kind, accounting_profit, nondeductible_expenses, nondeductible_reason_code, taxable_income, cit_rate, cit_expense, status, prepared_by, approved_by, row_version FROM tax.cit_working_paper WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<CitWorkingPaperDto>> ListCitAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(CitSel + "ORDER BY fiscal_year DESC, created_at DESC LIMIT @lim", ReadCit, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CitWorkingPaperDto?> GetCitAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(CitSel + "AND id = @id", ReadCit, ct, C(new SqlParam("id", id)));
    public Task InsertCitAsync(CitWorkingPaperDto c, decimal accProfit, decimal nonded, decimal taxable, decimal rate, decimal citExp, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.cit_working_paper (tenant_id, company_id, id, fiscal_year, period_kind, accounting_profit, nondeductible_expenses, nondeductible_reason_code, taxable_income, cit_rate, cit_expense, status, prepared_by) VALUES (@tenant, @company, @id, @fy, @pk, @ap, @nd, @rc, @ti, @cr, @ce, 'draft', @by)",
            ct, C(new SqlParam("id", c.Id), new SqlParam("fy", (long)c.FiscalYear), new SqlParam("pk", c.PeriodKind), new SqlParam("ap", accProfit), new SqlParam("nd", nonded), SqlParam.Text("rc", c.NondeductibleReasonCode), new SqlParam("ti", taxable), new SqlParam("cr", rate), new SqlParam("ce", citExp), new SqlParam("by", c.PreparedBy)));
    public async Task ApproveCitAsync(CitWorkingPaperDto c, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE tax.cit_working_paper SET status = 'approved', approved_by = @by, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", c.Id), new SqlParam("ver", c.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static CitWorkingPaperDto ReadCit(DbDataReader r) => new(r.GetGuid(0), (int)r.GetInt64(1), r.GetString(2), DecimalText.Format(r.GetDecimal(3)), DecimalText.Format(r.GetDecimal(4)), r.GetNullableString(5), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
}