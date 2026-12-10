using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Inventory;

public sealed partial class InventoryStore
{
    private const string PolSel = "SELECT id, code, item_group, costing_method, allow_negative_stock, effective_from, status, created_by, approved_by, row_version FROM inventory.cost_book_policy WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<CostBookPolicyDto>> ListCostPoliciesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(PolSel + "ORDER BY code LIMIT @lim", ReadPol, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CostBookPolicyDto?> GetCostPolicyAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(PolSel + "AND id = @id", ReadPol, ct, C(new SqlParam("id", id)));
    public Task InsertCostPolicyAsync(CostBookPolicyDto p, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.cost_book_policy (tenant_id, company_id, id, code, item_group, costing_method, allow_negative_stock, effective_from, status, created_by) VALUES (@tenant, @company, @id, @c, @ig, @m, @neg, @ef, 'draft', @by)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("c", p.Code), new SqlParam("ig", p.ItemGroup), new SqlParam("m", p.CostingMethod), new SqlParam("neg", p.AllowNegativeStock), new SqlParam("ef", p.EffectiveFrom, NpgsqlDbType.Date), new SqlParam("by", p.CreatedBy)));
    public async Task ActivateCostPolicyAsync(CostBookPolicyDto p, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE inventory.cost_book_policy SET status = 'active', approved_by = @by, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private const string RunSel = "SELECT id, period_key, costing_method, run_kind, adjustment_delta, status, journal_id, row_version FROM inventory.cost_run WHERE tenant_id = @tenant AND company_id = @company ";
    public async Task<IReadOnlyList<CostRunDto>> ListCostRunsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(RunSel + "ORDER BY created_at DESC LIMIT @lim", ReadRun, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CostRunDto?> FindCostRunAsync(string pk, string rk, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(RunSel + "AND period_key = @pk AND run_kind = @rk", ReadRun, ct, C(new SqlParam("pk", pk), new SqlParam("rk", rk)));
    public Task InsertCostRunAsync(CostRunDto r, decimal delta, Guid runBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.cost_run (tenant_id, company_id, id, period_key, costing_method, run_kind, adjustment_delta, status, journal_id, run_by) VALUES (@tenant, @company, @id, @pk, @m, @rk, @d, @s, @jid, @by)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("pk", r.PeriodKey), new SqlParam("m", r.CostingMethod), new SqlParam("rk", r.RunKind), new SqlParam("d", delta), new SqlParam("s", r.Status), new SqlParam("jid", r.JournalId, NpgsqlDbType.Uuid), new SqlParam("by", runBy)));

    private static CostBookPolicyDto ReadPol(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetBoolean(4), r.GetFieldValue<DateOnly>(5), r.GetString(6), r.GetGuid(7), r.GetNullableGuid(8), r.GetInt64(9));
    private static CostRunDto ReadRun(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetNullableGuid(6), r.GetInt64(7));
}
