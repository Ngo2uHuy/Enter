using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.Finance;

public sealed partial class FinanceFoundationStore
{
    private const string ReoSel = "SELECT id, fiscal_period_id, reason, requested_by, requested_at, status, approved_by, approved_at, step_up_verified, row_version FROM finance.fiscal_period_reopen_request WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<PeriodReopenRequestDto>> ListReopenRequestsAsync(Guid? periodId, int limit, CancellationToken ct)
        => await db.QueryAsync(ReoSel + "AND (@pid::uuid IS NULL OR fiscal_period_id = @pid) ORDER BY requested_at DESC LIMIT @lim",
            ReadReopen, ct, C(SqlParam.Uuid("pid", periodId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<PeriodReopenRequestDto?> GetReopenRequestAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(ReoSel + "AND id = @id", ReadReopen, ct, C(new SqlParam("id", id)));

    public Task InsertReopenRequestAsync(PeriodReopenRequestDto r, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.fiscal_period_reopen_request (tenant_id, company_id, id, fiscal_period_id, reason, requested_by, requested_at, status) VALUES (@tenant, @company, @id, @pid, @rsn, @by, @at, 'pending')",
            ct, C(new SqlParam("id", r.Id), new SqlParam("pid", r.FiscalPeriodId), new SqlParam("rsn", r.Reason), new SqlParam("by", r.RequestedBy), new SqlParam("at", r.RequestedAt)));

    public async Task ApproveReopenRequestAsync(PeriodReopenRequestDto r, FiscalPeriodDto p, Guid approvedBy, DateTimeOffset approvedAt, CancellationToken ct)
    {
        var n1 = await db.ExecuteAsync("UPDATE finance.fiscal_period_reopen_request SET status = 'approved', approved_by = @by, approved_at = @at, step_up_verified = true, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver AND status = 'pending'",
            ct, C(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("by", approvedBy), new SqlParam("at", approvedAt))).ConfigureAwait(false);
        var n2 = await db.ExecuteAsync("UPDATE finance.fiscal_period SET state = 'open', closed_by = NULL, closed_at = NULL, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version))).ConfigureAwait(false);
        if (n1 != 1 || n2 != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static PeriodReopenRequestDto ReadReopen(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetGuid(3), r.GetFieldValue<DateTimeOffset>(4), r.GetString(5), r.GetNullableGuid(6), r.IsDBNull(7) ? null : r.GetFieldValue<DateTimeOffset>(7), r.GetBoolean(8), r.GetInt64(9));
}
