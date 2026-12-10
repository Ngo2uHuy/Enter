using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

public sealed partial class FinanceFoundationStore
{
    private const string PerSel = "SELECT id, ledger_id, fiscal_year, period_no, start_date, end_date, state, closed_by, closed_at, row_version FROM finance.fiscal_period WHERE tenant_id = @tenant AND company_id = @company ";
    private const string SubSel = "SELECT fiscal_period_id, subledger, state, closed_by, closed_at, row_version FROM finance.fiscal_period_subledger WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<FiscalPeriodDto>> ListPeriodsAsync(Guid? ledgerId, int? fiscalYear, int limit, CancellationToken ct)
    {
        var periods = await db.QueryAsync(PerSel + "AND (@lid::uuid IS NULL OR ledger_id = @lid) AND (@fy::bigint IS NULL OR fiscal_year = @fy) ORDER BY fiscal_year DESC, period_no DESC LIMIT @lim",
            ReadPeriod, ct, C(SqlParam.Uuid("lid", ledgerId), new SqlParam("fy", fiscalYear is { } y ? (long)y : null, NpgsqlDbType.Bigint), new SqlParam("lim", limit))).ConfigureAwait(false);
        if (periods.Count == 0) return periods;
        var ids = periods.Select(p => p.Id).ToArray();
        var subs = await db.QueryAsync(SubSel + "AND fiscal_period_id = ANY(@ids) ORDER BY subledger", ReadSub, ct, C(new SqlParam("ids", ids, NpgsqlDbType.Array | NpgsqlDbType.Uuid))).ConfigureAwait(false);
        var byPeriod = subs.ToLookup(s => s.FiscalPeriodId);
        return periods.Select(p => p with { Subledgers = byPeriod[p.Id].ToList() }).ToList();
    }

    public async Task<FiscalPeriodDto?> GetPeriodAsync(Guid id, CancellationToken ct)
    {
        var p = await db.QuerySingleOrDefaultAsync(PerSel + "AND id = @id", ReadPeriod, ct, C(new SqlParam("id", id))).ConfigureAwait(false);
        if (p is null) return null;
        var subs = await db.QueryAsync(SubSel + "AND fiscal_period_id = @id ORDER BY subledger", ReadSub, ct, C(new SqlParam("id", id))).ConfigureAwait(false);
        return p with { Subledgers = subs };
    }

    public async Task<bool> HasOverlappingPeriodAsync(Guid ledgerId, DateOnly startDate, DateOnly endDate, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT EXISTS (SELECT 1 FROM finance.fiscal_period WHERE tenant_id = @tenant AND company_id = @company AND ledger_id = @lid AND start_date <= @ed AND end_date >= @sd)",
            r => r.GetBoolean(0), ct, C(new SqlParam("lid", ledgerId), new SqlParam("sd", startDate, NpgsqlDbType.Date), new SqlParam("ed", endDate, NpgsqlDbType.Date))).ConfigureAwait(false);

    public async Task InsertPeriodAsync(FiscalPeriodDto p, CancellationToken ct)
    {
        await db.ExecuteAsync("INSERT INTO finance.fiscal_period (tenant_id, company_id, id, ledger_id, fiscal_year, period_no, start_date, end_date, state) VALUES (@tenant, @company, @id, @lid, @fy, @pn, @sd, @ed, 'open')",
            ct, C(new SqlParam("id", p.Id), new SqlParam("lid", p.LedgerId), new SqlParam("fy", (long)p.FiscalYear), new SqlParam("pn", (long)p.PeriodNo), new SqlParam("sd", p.StartDate, NpgsqlDbType.Date), new SqlParam("ed", p.EndDate, NpgsqlDbType.Date))).ConfigureAwait(false);
        foreach (var s in p.Subledgers)
            await db.ExecuteAsync("INSERT INTO finance.fiscal_period_subledger (tenant_id, company_id, fiscal_period_id, subledger, state) VALUES (@tenant, @company, @pid, @sub, 'open')", ct, C(new SqlParam("pid", p.Id), new SqlParam("sub", s.Subledger))).ConfigureAwait(false);
    }

    public Task CloseSubledgerAsync(Guid periodId, string subledger, Guid closedBy, DateTimeOffset closedAt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.fiscal_period_subledger (tenant_id, company_id, fiscal_period_id, subledger, state, closed_by, closed_at) VALUES (@tenant, @company, @pid, @sub, 'closed', @by, @at) ON CONFLICT (tenant_id, company_id, fiscal_period_id, subledger) DO UPDATE SET state = 'closed', closed_by = EXCLUDED.closed_by, closed_at = EXCLUDED.closed_at, row_version = finance.fiscal_period_subledger.row_version + 1",
            ct, C(new SqlParam("pid", periodId), new SqlParam("sub", subledger), new SqlParam("by", closedBy), new SqlParam("at", closedAt)));

    public async Task UpdatePeriodStateAsync(FiscalPeriodDto p, string nextState, Guid? closedBy, DateTimeOffset? closedAt, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.fiscal_period SET state = @st, closed_by = @by, closed_at = @at, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("st", nextState), SqlParam.Uuid("by", closedBy), new SqlParam("at", closedAt, NpgsqlDbType.TimestampTz))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static FiscalPeriodDto ReadPeriod(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), (int)r.GetInt64(2), (int)r.GetInt64(3), r.GetFieldValue<DateOnly>(4), r.GetFieldValue<DateOnly>(5), r.GetString(6), r.GetNullableGuid(7), r.IsDBNull(8) ? null : r.GetFieldValue<DateTimeOffset>(8), r.GetInt64(9), []);
    private static SubledgerPeriodDto ReadSub(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetNullableGuid(3), r.IsDBNull(4) ? null : r.GetFieldValue<DateTimeOffset>(4), r.GetInt64(5));
}
