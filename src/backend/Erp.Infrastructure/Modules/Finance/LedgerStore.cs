using System.Security.Cryptography;
using System.Text;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Finance.Domain;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

/// <summary>Adapter ILedgerStore: master data GL (ledger, kỳ, tài khoản, dimension) bằng SQL hằng, company-scoped + RLS.</summary>
[Capability("FIN-03")]
internal sealed class LedgerStore(ErpDbContext db, IExecutionScopeAccessor scopeAccessor, IIdGenerator ids) : ILedgerStore
{
    private const string PeriodSql =
        "SELECT ledger_id, id, start_date, end_date, state FROM finance.fiscal_period "
        + "WHERE tenant_id = @tenant AND company_id = @company AND ledger_id = @ledger AND @date BETWEEN start_date AND end_date";

    public Task<LedgerInfo?> GetLedgerAsync(Guid ledgerId, CancellationToken cancellationToken) =>
        db.QuerySingleOrDefaultAsync(
            "SELECT l.id, l.code, l.functional_currency, c.minor_unit, l.state FROM finance.ledger l "
            + "JOIN platform.currency c ON c.code = l.functional_currency "
            + "WHERE l.tenant_id = @tenant AND l.company_id = @company AND l.id = @id",
            r => new LedgerInfo(r.GetGuid(0), r.GetString(1), r.GetString(2), checked((int)r.GetInt64(3)), r.GetString(4)),
            cancellationToken,
            [.. Scope(), new("id", ledgerId)]);

    public Task<PeriodLock?> FindPeriodAsync(Guid ledgerId, DateOnly postingDate, CancellationToken cancellationToken) =>
        db.QuerySingleOrDefaultAsync(PeriodSql, MapPeriod, cancellationToken, PeriodParams(ledgerId, postingDate));

    public Task<PeriodLock?> LockPeriodForShareAsync(Guid ledgerId, DateOnly postingDate, CancellationToken cancellationToken) =>
        db.QuerySingleOrDefaultAsync(
            "SELECT ledger_id, id, start_date, end_date, state FROM finance.fiscal_period "
            + "WHERE tenant_id = @tenant AND company_id = @company AND ledger_id = @ledger AND @date BETWEEN start_date AND end_date FOR SHARE",
            MapPeriod,
            cancellationToken,
            PeriodParams(ledgerId, postingDate));

    public async Task<IReadOnlyDictionary<Guid, AccountInfo>> GetAccountsAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accountIds);
        if (accountIds.Count == 0)
        {
            return new Dictionary<Guid, AccountInfo>();
        }

        var rows = await db.QueryAsync(
            "SELECT a.id, a.code, a.postable, a.status, a.effective_from, a.effective_to, "
            + "coalesce(array_agg(r.dimension_type_id) FILTER (WHERE r.required), '{}') "
            + "FROM finance.account a "
            + "LEFT JOIN finance.account_dimension_rule r ON r.tenant_id = a.tenant_id AND r.company_id = a.company_id AND r.account_id = a.id "
            + "WHERE a.tenant_id = @tenant AND a.company_id = @company AND a.id = ANY(@ids) "
            + "GROUP BY a.id, a.code, a.postable, a.status, a.effective_from, a.effective_to",
            r => new AccountInfo(
                r.GetGuid(0),
                r.GetString(1),
                r.GetBoolean(2),
                r.GetString(3),
                r.GetFieldValue<DateOnly>(4),
                r.GetNullableDate(5),
                r.GetFieldValue<Guid[]>(6)),
            cancellationToken,
            [.. Scope(), new("ids", accountIds.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid)]).ConfigureAwait(false);
        return rows.ToDictionary(a => a.Id);
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyCollection<Guid>>> GetDimensionSetTypesAsync(IReadOnlyCollection<Guid> dimensionSetIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dimensionSetIds);
        if (dimensionSetIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyCollection<Guid>>();
        }

        var rows = await db.QueryAsync(
            "SELECT dimension_set_id, array_agg(dimension_type_id) FROM finance.dimension_set_member "
            + "WHERE tenant_id = @tenant AND company_id = @company AND dimension_set_id = ANY(@ids) GROUP BY dimension_set_id",
            r => (Set: r.GetGuid(0), Types: r.GetFieldValue<Guid[]>(1)),
            cancellationToken,
            [.. Scope(), new("ids", dimensionSetIds.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid)]).ConfigureAwait(false);
        return rows.ToDictionary(r => r.Set, r => (IReadOnlyCollection<Guid>)r.Types);
    }

    public async Task<Guid?> ResolveDimensionSetAsync(IReadOnlyCollection<Guid> dimensionValueIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dimensionValueIds);
        var valueIds = dimensionValueIds.Distinct().ToArray();
        if (valueIds.Length == 0)
        {
            return null;
        }

        var members = await db.QueryAsync(
            "SELECT v.id, v.dimension_type_id FROM finance.dimension_value v "
            + "JOIN finance.dimension_type t ON t.tenant_id = v.tenant_id AND t.company_id = v.company_id AND t.id = v.dimension_type_id "
            + "WHERE v.tenant_id = @tenant AND v.company_id = @company AND v.id = ANY(@ids) AND v.status = 'active' AND t.status = 'active'",
            r => (Value: r.GetGuid(0), Type: r.GetGuid(1)),
            cancellationToken,
            [.. Scope(), new("ids", valueIds, NpgsqlDbType.Array | NpgsqlDbType.Uuid)]).ConfigureAwait(false);
        if (members.Count != valueIds.Length || members.Select(m => m.Type).Distinct().Count() != members.Count)
        {
            throw new ErpException(FinanceErrors.DimensionInvalid());
        }

        // Hash chuẩn hóa (sắp theo type) → cùng tổ hợp value dùng chung một dimension_set.
        var ordered = members.OrderBy(m => m.Type).ToList();
        var canonical = string.Join(';', ordered.Select(m => $"{m.Type:N}={m.Value:N}"));
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        var newId = ids.NewId();

        var inserted = await db.QuerySingleOrDefaultAsync(
            "INSERT INTO finance.dimension_set (tenant_id, company_id, id, set_hash) VALUES (@tenant, @company, @id, @hash) "
            + "ON CONFLICT (tenant_id, company_id, set_hash) DO NOTHING RETURNING id",
            r => (Guid?)r.GetGuid(0),
            cancellationToken,
            [.. Scope(), new("id", newId), SqlParam.Text("hash", hash)]).ConfigureAwait(false);
        if (inserted is null)
        {
            return await db.QuerySingleOrDefaultAsync(
                "SELECT id FROM finance.dimension_set WHERE tenant_id = @tenant AND company_id = @company AND set_hash = @hash",
                r => (Guid?)r.GetGuid(0),
                cancellationToken,
                [.. Scope(), SqlParam.Text("hash", hash)]).ConfigureAwait(false)
                ?? throw new ErpException(FinanceErrors.DimensionInvalid());
        }

        await db.ExecuteAsync(
            "INSERT INTO finance.dimension_set_member (tenant_id, company_id, dimension_set_id, dimension_type_id, dimension_value_id) "
            + "SELECT @tenant, @company, @set, m.type_id, m.value_id FROM unnest(@types, @values) AS m(type_id, value_id)",
            cancellationToken,
            [
                .. Scope(),
                new("set", newId),
                new("types", ordered.Select(m => m.Type).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid),
                new("values", ordered.Select(m => m.Value).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid),
            ]).ConfigureAwait(false);
        return newId;
    }

    private static PeriodLock MapPeriod(System.Data.Common.DbDataReader r) =>
        new(r.GetGuid(0), r.GetGuid(1), r.GetFieldValue<DateOnly>(2), r.GetFieldValue<DateOnly>(3), r.GetString(4));

    private SqlParam[] PeriodParams(Guid ledgerId, DateOnly postingDate) => [.. Scope(), new("ledger", ledgerId), SqlParam.Date("date", postingDate)];

    private SqlParam[] Scope()
    {
        var scope = scopeAccessor.Current;
        return [new("tenant", scope.RequiredTenant.Value), new("company", scope.RequiredCompany.Value)];
    }
}
