using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

public sealed partial class FinanceFoundationStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IFinanceFoundationStore
{
    private const string LedSel = "SELECT id, code, name, ledger_type, accounting_standard, functional_currency, state, row_version FROM finance.ledger WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<LedgerDto>> ListLedgersAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(LedSel + "ORDER BY code LIMIT @lim", ReadLedger, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<LedgerDto?> GetLedgerByIdAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(LedSel + "AND id = @id", ReadLedger, ct, C(new SqlParam("id", id)));

    public Task InsertLedgerAsync(LedgerDto l, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.ledger (tenant_id, company_id, id, code, name, ledger_type, accounting_standard, functional_currency, state) VALUES (@tenant, @company, @id, @code, @name, @lt, @std, @cur, 'active')",
            ct, C(new SqlParam("id", l.Id), new SqlParam("code", l.Code), new SqlParam("name", l.Name), new SqlParam("lt", l.LedgerType), new SqlParam("std", l.AccountingStandard), new SqlParam("cur", l.FunctionalCurrency)));

    public async Task<IReadOnlyList<FinanceDimensionTypeDto>> ListDimensionTypesAsync(CancellationToken ct)
        => await db.QueryAsync("SELECT id, code, name, status FROM finance.dimension_type WHERE tenant_id = @tenant AND company_id = @company ORDER BY code",
            r => new FinanceDimensionTypeDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3)), ct, C()).ConfigureAwait(false);

    public Task InsertDimensionTypeAsync(FinanceDimensionTypeDto t, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.dimension_type (tenant_id, company_id, id, code, name, status) VALUES (@tenant, @company, @id, @code, @name, 'active')",
            ct, C(new SqlParam("id", t.Id), new SqlParam("code", t.Code), new SqlParam("name", t.Name)));

    public async Task<IReadOnlyList<FinanceDimensionValueDto>> ListDimensionValuesAsync(Guid? typeId, CancellationToken ct)
        => await db.QueryAsync("SELECT id, dimension_type_id, code, name, status FROM finance.dimension_value WHERE tenant_id = @tenant AND company_id = @company AND (@tid::uuid IS NULL OR dimension_type_id = @tid) ORDER BY code",
            r => new FinanceDimensionValueDto(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetString(4)), ct, C(SqlParam.Uuid("tid", typeId))).ConfigureAwait(false);

    public Task InsertDimensionValueAsync(FinanceDimensionValueDto v, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.dimension_value (tenant_id, company_id, id, dimension_type_id, code, name, status) VALUES (@tenant, @company, @id, @tid, @code, @name, 'active')",
            ct, C(new SqlParam("id", v.Id), new SqlParam("tid", v.DimensionTypeId), new SqlParam("code", v.Code), new SqlParam("name", v.Name)));

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static LedgerDto ReadLedger(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetInt64(7));
}
