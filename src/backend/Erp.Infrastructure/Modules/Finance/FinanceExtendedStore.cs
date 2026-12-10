using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

public sealed partial class FinanceExtendedStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IFinanceExtendedStore
{
    public async Task<IReadOnlyList<PostingMappingRuleDto>> ListMappingsAsync(string? regimeId, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, event_type, regime_id, version_no, debit_role, credit_role, tax_role, description, status, created_by, approved_by, row_version FROM finance.posting_mapping_rule WHERE tenant_id = @tenant AND company_id = @company AND (@r::text IS NULL OR regime_id = @r) ORDER BY event_type LIMIT @lim",
            ReadMapping, ct, C(SqlParam.Text("r", regimeId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<PostingMappingRuleDto?> GetMappingAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, event_type, regime_id, version_no, debit_role, credit_role, tax_role, description, status, created_by, approved_by, row_version FROM finance.posting_mapping_rule WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadMapping, ct, C(new SqlParam("id", id)));

    public Task InsertMappingAsync(PostingMappingRuleDto m, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.posting_mapping_rule (tenant_id, company_id, id, event_type, regime_id, version_no, debit_role, credit_role, tax_role, description, status, created_by) VALUES (@tenant, @company, @id, @et, @reg, @vn, @dr, @cr, @tr, @desc, 'draft', @by)",
            ct, C(new SqlParam("id", m.Id), new SqlParam("et", m.EventType), new SqlParam("reg", m.RegimeId), new SqlParam("vn", m.VersionNo), new SqlParam("dr", m.DebitRole), new SqlParam("cr", m.CreditRole), SqlParam.Text("tr", m.TaxRole), new SqlParam("desc", m.Description), new SqlParam("by", m.CreatedBy)));

    public async Task ActivateMappingAsync(PostingMappingRuleDto m, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.posting_mapping_rule SET status = 'active', approved_by = @by, approved_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver AND status = 'draft'", ct, C(new SqlParam("id", m.Id), new SqlParam("ver", m.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<RecurringTemplateDto>> ListRecurringAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, code, name, ledger_id, frequency, auto_reverse_next_period, next_run_date, lines_json::text, policy_version, status, last_run_period_key, created_by, approved_by, row_version FROM finance.recurring_template WHERE tenant_id = @tenant AND company_id = @company ORDER BY code LIMIT @lim", ReadRec, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<RecurringTemplateDto?> GetRecurringAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, code, name, ledger_id, frequency, auto_reverse_next_period, next_run_date, lines_json::text, policy_version, status, last_run_period_key, created_by, approved_by, row_version FROM finance.recurring_template WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadRec, ct, C(new SqlParam("id", id)));

    public Task InsertRecurringAsync(RecurringTemplateDto t, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.recurring_template (tenant_id, company_id, id, code, name, ledger_id, frequency, auto_reverse_next_period, next_run_date, lines_json, policy_version, status, created_by) VALUES (@tenant, @company, @id, @c, @n, @lid, @fr, @ar, @dt, @lj::jsonb, @pv, 'draft', @by)",
            ct, C(new SqlParam("id", t.Id), new SqlParam("c", t.Code), new SqlParam("n", t.Name), new SqlParam("lid", t.LedgerId), new SqlParam("fr", t.Frequency), new SqlParam("ar", t.AutoReverseNextPeriod), new SqlParam("dt", t.NextRunDate, NpgsqlDbType.Date), new SqlParam("lj", t.LinesJson), new SqlParam("pv", t.PolicyVersion), new SqlParam("by", t.CreatedBy)));

    public async Task UpdateRecurringStatusAsync(RecurringTemplateDto t, string st, Guid? by, string? lr, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.recurring_template SET status = @st, approved_by = @by, last_run_period_key = @lr, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", t.Id), new SqlParam("ver", t.Version), new SqlParam("st", st), SqlParam.Uuid("by", by), SqlParam.Text("lr", lr))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static PostingMappingRuleDto ReadMapping(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt64(3), r.GetString(4), r.GetString(5), r.IsDBNull(6) ? null : r.GetString(6), r.GetString(7), r.GetString(8), r.GetGuid(9), r.GetNullableGuid(10), r.GetInt64(11));
    private static RecurringTemplateDto ReadRec(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetGuid(3), r.GetString(4), r.GetBoolean(5), r.GetFieldValue<DateOnly>(6), r.GetString(7), r.GetString(8), r.GetString(9), r.IsDBNull(10) ? null : r.GetString(10), r.GetGuid(11), r.GetNullableGuid(12), r.GetInt64(13));
}
