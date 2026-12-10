using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Treasury.Application;
using Erp.Core.Modules.Treasury.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Erp.Infrastructure.Modules.Treasury;

public sealed partial class TreasuryStore(ErpDbContext db, IExecutionScopeAccessor scopes) : ITreasuryStore
{
    private const string AccSel = "SELECT id, code, name, account_kind, bank_name, account_number, currency_code, gl_account_id, authorized_signer_id, status, created_by, approved_by, row_version FROM treasury.cash_account WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<CashAccountDto>> ListAccountsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(AccSel + "ORDER BY code LIMIT @lim", ReadAcc, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CashAccountDto?> GetAccountAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(AccSel + "AND id = @id", ReadAcc, ct, C(new SqlParam("id", id)));
    public Task InsertAccountAsync(CashAccountDto a, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO treasury.cash_account (tenant_id, company_id, id, code, name, account_kind, bank_name, account_number, currency_code, gl_account_id, authorized_signer_id, status, created_by) VALUES (@tenant, @company, @id, @c, @n, @k, @bn, @an, @cur, @gl, @sig, 'pending_approval', @by)",
            ct, C(new SqlParam("id", a.Id), new SqlParam("c", a.Code), new SqlParam("n", a.Name), new SqlParam("k", a.AccountKind), SqlParam.Text("bn", a.BankName), SqlParam.Text("an", a.AccountNumber), new SqlParam("cur", a.CurrencyCode), new SqlParam("gl", a.GlAccountId), SqlParam.Uuid("sig", a.AuthorizedSignerId), new SqlParam("by", a.CreatedBy)));
    public async Task UpdateAccountAsync(CashAccountDto a, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE treasury.cash_account SET status = @st, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", a.Id), new SqlParam("ver", a.Version), new SqlParam("st", a.Status), SqlParam.Uuid("ab", a.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static CashAccountDto ReadAcc(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), r.GetString(6), r.GetGuid(7), r.GetNullableGuid(8), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
}

public static class TreasuryInfrastructureModule
{
    public static IServiceCollection AddTreasuryModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, TreasuryPermissionModule>();
        services.AddScoped<ITreasuryStore, TreasuryStore>();
        services.AddScoped<TreasuryAccountService>();
        services.AddScoped<TreasuryPaymentService>();
        services.AddScoped<TreasuryReconService>();
        services.AddScoped<TreasuryBatchAndLoanService>();
        return services;
    }
}
