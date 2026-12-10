using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.MasterData.Application;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.MasterData;

public sealed class RatesTermsCoaStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IRatesTermsCoaStore
{
    private const string RateSelect = "SELECT id, rate_type, from_currency, to_currency, quote_basis, rate, effective_date, source_name, status, created_by, approved_by, row_version FROM master.exchange_rate WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<ExchangeRateDto>> ListRatesAsync(string? rateType, DateOnly? asOf, int limit, CancellationToken ct)
        => await db.QueryAsync(RateSelect + "AND (@rt::text IS NULL OR rate_type = @rt) AND (@dt::date IS NULL OR effective_date <= @dt) ORDER BY effective_date DESC, id DESC LIMIT @limit",
            ReadRate, ct, C(SqlParam.Text("rt", rateType), new SqlParam("dt", asOf, NpgsqlDbType.Date), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<ExchangeRateDto?> GetRateAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(RateSelect + "AND id = @id", ReadRate, ct, C(new SqlParam("id", id)));

    public Task InsertRateAsync(ExchangeRateDto r, decimal numericRate, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO master.exchange_rate (tenant_id, company_id, id, rate_type, from_currency, to_currency, quote_basis, rate, effective_date, source_name, status, created_by) VALUES (@tenant, @company, @id, @rt, @fc, @tc, @qb, @rate, @dt, @src, 'draft', @actor)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("rt", r.RateType), new SqlParam("fc", r.FromCurrency), new SqlParam("tc", r.ToCurrency), new SqlParam("qb", r.QuoteBasis),
                new SqlParam("rate", numericRate), new SqlParam("dt", r.EffectiveDate, NpgsqlDbType.Date), new SqlParam("src", r.SourceName), new SqlParam("actor", r.CreatedBy)));

    public async Task ApproveRateAsync(ExchangeRateDto r, Guid approvedBy, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync("UPDATE master.exchange_rate SET status = 'approved', approved_by = @app, approved_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver AND status = 'draft'",
            ct, C(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("app", approvedBy))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<PaymentTermDto>> ListPaymentTermsAsync(string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, code, name, net_days, cutoff_day, holiday_policy, status, row_version FROM master.payment_term WHERE tenant_id = @tenant AND (@after::text IS NULL OR code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY code COLLATE \"C\" LIMIT @limit",
            r => new PaymentTermDto(r.GetGuid(0), r.GetString(1), r.GetString(2), (int)r.GetInt64(3), r.IsDBNull(4) ? null : (int)r.GetInt64(4), r.GetString(5), r.GetString(6), r.GetInt64(7)),
            ct, T(SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task InsertPaymentTermAsync(PaymentTermDto t, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO master.payment_term (tenant_id, id, code, name, net_days, cutoff_day, holiday_policy, status) VALUES (@tenant, @id, @code, @name, @days, @cut, @hp, 'active')",
            ct, T(new SqlParam("id", t.Id), new SqlParam("code", t.Code), new SqlParam("name", t.Name), new SqlParam("days", (long)t.NetDays),
                new SqlParam("cut", t.CutoffDay is { } d ? (long)d : null, NpgsqlDbType.Bigint), new SqlParam("hp", t.HolidayPolicy)));

    private const string AccSelect =
        "SELECT a.id, a.code, a.name, a.account_type, a.normal_side, a.postable, a.status, a.effective_from, a.effective_to, a.parent_id, "
        + "EXISTS (SELECT 1 FROM finance.journal_line l WHERE l.tenant_id = a.tenant_id AND l.company_id = a.company_id AND l.account_id = a.id), a.row_version "
        + "FROM finance.account a WHERE a.tenant_id = @tenant AND a.company_id = @company ";

    public async Task<IReadOnlyList<CoaAccountDto>> ListAccountsAsync(string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync(AccSelect + "AND (@after::text IS NULL OR a.code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY a.code COLLATE \"C\" LIMIT @limit",
            ReadAccount, ct, C(SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<CoaAccountDto?> GetAccountAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(AccSelect + "AND a.id = @id", ReadAccount, ct, C(new SqlParam("id", id)));

    public Task InsertAccountAsync(CoaAccountDto a, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.account (tenant_id, company_id, id, code, name, account_type, normal_side, postable, status, effective_from, effective_to, parent_id) VALUES (@tenant, @company, @id, @code, @name, @type, @side, @post, @st, @from, @to, @parent)",
            ct, C(new SqlParam("id", a.Id), new SqlParam("code", a.Code), new SqlParam("name", a.Name), new SqlParam("type", a.AccountType), new SqlParam("side", a.NormalSide),
                new SqlParam("post", a.Postable), new SqlParam("st", a.Status), new SqlParam("from", a.EffectiveFrom, NpgsqlDbType.Date), new SqlParam("to", a.EffectiveTo, NpgsqlDbType.Date), SqlParam.Uuid("parent", a.ParentId)));

    public async Task UpdateAccountAsync(CoaAccountDto a, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync("UPDATE finance.account SET code = @code, name = @name, account_type = @type, normal_side = @side, postable = @post, status = @st, effective_from = @from, effective_to = @to, parent_id = @parent, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", a.Id), new SqlParam("ver", a.Version), new SqlParam("code", a.Code), new SqlParam("name", a.Name), new SqlParam("type", a.AccountType),
                new SqlParam("side", a.NormalSide), new SqlParam("post", a.Postable), new SqlParam("st", a.Status), new SqlParam("from", a.EffectiveFrom, NpgsqlDbType.Date), new SqlParam("to", a.EffectiveTo, NpgsqlDbType.Date), SqlParam.Uuid("parent", a.ParentId))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<AccountRoleBindingDto>> ListRoleBindingsAsync(string? regimeId, int? fiscalYear, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT b.id, b.regime_id, b.fiscal_year, b.account_role, b.account_id, a.code, b.required_dimensions, b.binding_status, b.row_version "
            + "FROM master.coa_account_role_binding b JOIN finance.account a ON a.tenant_id = b.tenant_id AND a.company_id = b.company_id AND a.id = b.account_id "
            + "WHERE b.tenant_id = @tenant AND b.company_id = @company AND (@reg::text IS NULL OR b.regime_id = @reg) AND (@fy::bigint IS NULL OR b.fiscal_year = @fy) ORDER BY b.account_role LIMIT 100",
            r => new AccountRoleBindingDto(r.GetGuid(0), r.GetString(1), (int)r.GetInt64(2), r.GetString(3), r.GetGuid(4), r.GetString(5), r.GetFieldValue<string[]>(6), r.GetString(7), r.GetInt64(8)),
            ct, C(SqlParam.Text("reg", regimeId), new SqlParam("fy", fiscalYear is { } y ? (long)y : null, NpgsqlDbType.Bigint))).ConfigureAwait(false);

    public Task UpsertRoleBindingAsync(AccountRoleBindingDto b, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO master.coa_account_role_binding (tenant_id, company_id, id, regime_id, fiscal_year, account_role, account_id, required_dimensions, binding_status) "
            + "VALUES (@tenant, @company, @id, @reg, @fy, @role, @acc, @dims, @st) "
            + "ON CONFLICT (tenant_id, company_id, regime_id, fiscal_year, account_role) DO UPDATE SET account_id = EXCLUDED.account_id, required_dimensions = EXCLUDED.required_dimensions, binding_status = EXCLUDED.binding_status, row_version = master.coa_account_role_binding.row_version + 1",
            ct, C(new SqlParam("id", b.Id), new SqlParam("reg", b.RegimeId), new SqlParam("fy", (long)b.FiscalYear), new SqlParam("role", b.AccountRole),
                new SqlParam("acc", b.AccountId), new SqlParam("dims", b.RequiredDimensions.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Text), new SqlParam("st", b.BindingStatus)));

    private static CoaAccountDto ReadAccount(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetBoolean(5), r.GetString(6), r.GetFieldValue<DateOnly>(7), r.IsDBNull(8) ? null : r.GetFieldValue<DateOnly>(8), r.GetNullableGuid(9), r.GetBoolean(10), r.GetInt64(11));
    private SqlParam[] T(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static ExchangeRateDto ReadRate(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), r.GetFieldValue<DateOnly>(6), r.GetString(7), r.GetString(8), r.GetGuid(9), r.GetNullableGuid(10), r.GetInt64(11));
}
