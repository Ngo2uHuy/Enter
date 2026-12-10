using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Foundation;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Foundation;

public sealed class LegalEntityStore(ErpDbContext db, IExecutionScopeAccessor scopes) : ILegalEntityStore
{
    private const string CompanySelect =
        "SELECT c.id, c.group_id, c.code, c.legal_name, c.tax_registration, c.country_code, c.functional_currency, c.timezone, "
        + "c.fiscal_year_start_month, c.accounting_regime, c.state, c.row_version, "
        + "EXISTS (SELECT 1 FROM finance.journal j WHERE j.tenant_id = c.tenant_id AND j.company_id = c.id AND j.state = 'posted') "
        + "FROM platform.company c WHERE c.tenant_id = @tenant ";

    public async Task<IReadOnlyList<EntityGroup>> ListGroupsAsync(string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT id, code, name, reporting_currency, state, row_version FROM platform.entity_group "
            + "WHERE tenant_id = @tenant AND (@after::text IS NULL OR code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY code COLLATE \"C\" LIMIT @limit",
            r => new EntityGroup(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt64(5)),
            ct, P(SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);

    public async Task<bool> GroupExistsAsync(Guid groupId, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM platform.entity_group WHERE tenant_id = @tenant AND id = @id AND state = 'active')",
            r => r.GetBoolean(0), ct, P(new SqlParam("id", groupId))).ConfigureAwait(false);

    public Task InsertGroupAsync(EntityGroup g, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO platform.entity_group (tenant_id, id, code, name, reporting_currency, state) VALUES (@tenant, @id, @code, @name, @cur, @state)",
            ct, P(new SqlParam("id", g.Id), new SqlParam("code", g.Code), new SqlParam("name", g.Name), new SqlParam("cur", g.ReportingCurrency), new SqlParam("state", g.State)));

    public async Task<IReadOnlyList<LegalEntity>> ListLegalEntitiesAsync(string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync(CompanySelect + "AND (@after::text IS NULL OR c.code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY c.code COLLATE \"C\" LIMIT @limit",
            ReadCompany, ct, P(SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<LegalEntity?> GetLegalEntityAsync(Guid companyId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(CompanySelect + "AND c.id = @id", ReadCompany, ct, P(new SqlParam("id", companyId)));

    public async Task<int> CountActiveCompaniesAsync(CancellationToken ct)
        => (int)await db.QuerySingleOrDefaultAsync("SELECT count(*) FROM platform.company WHERE tenant_id = @tenant AND state <> 'closed'",
            r => r.GetInt64(0), ct, P()).ConfigureAwait(false);

    public Task InsertLegalEntityAsync(LegalEntity e, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO platform.company (tenant_id, id, group_id, code, legal_name, tax_registration, country_code, functional_currency, timezone, fiscal_year_start_month, accounting_regime, state) "
            + "VALUES (@tenant, @id, @group, @code, @name, @tax, @country, @cur, @tz, @fym, @regime, @state)",
            ct, P(new SqlParam("id", e.Id), SqlParam.Uuid("group", e.GroupId), new SqlParam("code", e.Code), new SqlParam("name", e.LegalName),
                SqlParam.Text("tax", e.TaxRegistration), new SqlParam("country", e.CountryCode), new SqlParam("cur", e.FunctionalCurrency),
                new SqlParam("tz", e.Timezone), new SqlParam("fym", (long)e.FiscalYearStartMonth), new SqlParam("regime", e.AccountingRegime), new SqlParam("state", e.State)));

    public async Task<IReadOnlyList<LegalEntityChange>> ListChangesAsync(Guid companyId, int limit, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT id, target_company_id, base_version, legal_name, tax_registration, functional_currency, accounting_regime, status, proposed_by, approved_by, checksum, reason "
            + "FROM platform.company_change_request WHERE tenant_id = @tenant AND target_company_id = @id ORDER BY created_at DESC LIMIT @limit",
            ReadChange, ct, P(new SqlParam("id", companyId), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<LegalEntityChange?> GetChangeAsync(Guid changeId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT id, target_company_id, base_version, legal_name, tax_registration, functional_currency, accounting_regime, status, proposed_by, approved_by, checksum, reason "
            + "FROM platform.company_change_request WHERE tenant_id = @tenant AND id = @id", ReadChange, ct, P(new SqlParam("id", changeId)));

    public async Task InsertChangeAsync(LegalEntityChange c, CancellationToken ct)
    {
        await db.ExecuteAsync("UPDATE platform.company_change_request SET status = 'superseded' WHERE tenant_id = @tenant AND target_company_id = @cid AND status = 'pending_approval'",
            ct, P(new SqlParam("cid", c.CompanyId))).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO platform.company_change_request (tenant_id, id, target_company_id, base_version, legal_name, tax_registration, functional_currency, accounting_regime, status, proposed_by, checksum, reason) "
            + "VALUES (@tenant, @id, @cid, @base, @name, @tax, @cur, @regime, 'pending_approval', @actor, @checksum, @reason)",
            ct, P(new SqlParam("id", c.Id), new SqlParam("cid", c.CompanyId), new SqlParam("base", c.BaseVersion), new SqlParam("name", c.LegalName),
                SqlParam.Text("tax", c.TaxRegistration), new SqlParam("cur", c.FunctionalCurrency), new SqlParam("regime", c.AccountingRegime),
                new SqlParam("actor", c.ProposedBy), new SqlParam("checksum", c.Checksum), new SqlParam("reason", c.Reason))).ConfigureAwait(false);
    }

    public async Task ApplyChangeAsync(LegalEntity current, LegalEntityChange c, CancellationToken ct)
    {
        await db.ExecuteAsync("UPDATE platform.company_change_request SET status = 'approved', approved_by = @actor, approved_at = clock_timestamp() WHERE tenant_id = @tenant AND id = @id AND status = 'pending_approval'",
            ct, P(new SqlParam("id", c.Id), new SqlParam("actor", scopes.Current.RequiredUser.Value))).ConfigureAwait(false);
        var updated = await db.ExecuteAsync(
            "UPDATE platform.company SET legal_name = @name, tax_registration = @tax, functional_currency = @cur, accounting_regime = @regime, row_version = row_version + 1, updated_at = clock_timestamp() "
            + "WHERE tenant_id = @tenant AND id = @id AND row_version = @ver",
            ct, P(new SqlParam("id", current.Id), new SqlParam("ver", current.Version), new SqlParam("name", c.LegalName),
                SqlParam.Text("tax", c.TaxRegistration), new SqlParam("cur", c.FunctionalCurrency), new SqlParam("regime", c.AccountingRegime))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] P(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    private static LegalEntity ReadCompany(DbDataReader r) => new(r.GetGuid(0), r.GetNullableGuid(1), r.GetString(2), r.GetString(3), r.GetNullableString(4), r.GetString(5), r.GetString(6), r.GetString(7), (int)r.GetInt64(8), r.GetString(9), r.GetString(10), r.GetInt64(11), r.GetBoolean(12));
    private static LegalEntityChange ReadChange(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetInt64(2), r.GetString(3), r.GetNullableString(4), r.GetString(5), r.GetString(6), r.GetString(7), r.GetGuid(8), r.GetNullableGuid(9), r.GetString(10), r.GetString(11));
}
