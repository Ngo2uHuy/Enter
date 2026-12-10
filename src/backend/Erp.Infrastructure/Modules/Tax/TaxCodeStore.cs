using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Tax.Application;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Tax;

public sealed class TaxCodeStore(ErpDbContext db, IExecutionScopeAccessor scopes) : ITaxCodeStore
{
    private const string Sel = "SELECT id, country_code, code, name, tax_kind, rate, price_mode, rounding_mode, recoverable, account_role, effective_from, effective_to, legal_basis, status, created_by, approved_by, row_version FROM tax.tax_code WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<TaxCodeDto>> ListAsync(DateOnly? effectiveOn, int limit, CancellationToken ct)
        => await db.QueryAsync(Sel + "AND (@dt::date IS NULL OR (effective_from <= @dt AND (effective_to IS NULL OR effective_to >= @dt))) ORDER BY code, effective_from DESC LIMIT @lim",
            Read, ct, C(new SqlParam("dt", effectiveOn, NpgsqlDbType.Date), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<TaxCodeDto?> GetAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(Sel + "AND id = @id", Read, ct, C(new SqlParam("id", id)));

    public Task<TaxCodeDto?> FindEffectiveAsync(string code, DateOnly onDate, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(Sel + "AND code = @code AND status = 'approved' AND effective_from <= @dt AND (effective_to IS NULL OR effective_to >= @dt) ORDER BY effective_from DESC LIMIT 1",
            Read, ct, C(new SqlParam("code", code), new SqlParam("dt", onDate, NpgsqlDbType.Date)));

    public Task InsertAsync(TaxCodeDto t, decimal rate, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO tax.tax_code (tenant_id, company_id, id, country_code, code, name, tax_kind, rate, price_mode, rounding_mode, recoverable, account_role, effective_from, effective_to, legal_basis, status, created_by) VALUES (@tenant, @company, @id, @cc, @code, @name, @kind, @rate, @pm, @rm, @rec, @role, @ef, @et, @lb, 'draft', @by)",
            ct, C(new SqlParam("id", t.Id), new SqlParam("cc", t.CountryCode), new SqlParam("code", t.Code), new SqlParam("name", t.Name), new SqlParam("kind", t.TaxKind), new SqlParam("rate", rate), new SqlParam("pm", t.PriceMode), new SqlParam("rm", t.RoundingMode), new SqlParam("rec", t.Recoverable), new SqlParam("role", t.AccountRole), new SqlParam("ef", t.EffectiveFrom, NpgsqlDbType.Date), new SqlParam("et", t.EffectiveTo, NpgsqlDbType.Date), new SqlParam("lb", t.LegalBasis), new SqlParam("by", t.CreatedBy)));

    public async Task ApproveAsync(TaxCodeDto t, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE tax.tax_code SET status = 'approved', approved_by = @by, approved_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver AND status = 'draft'",
            ct, C(new SqlParam("id", t.Id), new SqlParam("ver", t.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static TaxCodeDto Read(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetString(7), r.GetBoolean(8), r.GetString(9), r.GetFieldValue<DateOnly>(10), r.IsDBNull(11) ? null : r.GetFieldValue<DateOnly>(11), r.GetString(12), r.GetString(13), r.GetGuid(14), r.GetNullableGuid(15), r.GetInt64(16));
}
