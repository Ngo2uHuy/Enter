using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

public sealed partial class FinanceExtendedStore
{
    public async Task<IReadOnlyList<CashflowPolicyDto>> ListCashflowPoliciesAsync(Guid? ledgerId, CancellationToken ct)
        => await db.QueryAsync("SELECT id, ledger_id, method, mapping_version, status, proposed_by, approved_by, row_version FROM finance.cashflow_policy WHERE tenant_id = @tenant AND company_id = @company AND (@lid::uuid IS NULL OR ledger_id = @lid) ORDER BY created_at DESC LIMIT 50",
            r => new CashflowPolicyDto(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetInt64(3), r.GetString(4), r.GetGuid(5), r.GetNullableGuid(6), r.GetInt64(7)), ct, C(SqlParam.Uuid("lid", ledgerId))).ConfigureAwait(false);

    public Task InsertCashflowPolicyAsync(CashflowPolicyDto p, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.cashflow_policy (tenant_id, company_id, id, ledger_id, method, mapping_version, status, proposed_by) VALUES (@tenant, @company, @id, @lid, @m, @mv, 'pending_approval', @by)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("lid", p.LedgerId), new SqlParam("m", p.Method), new SqlParam("mv", p.MappingVersion), new SqlParam("by", p.ProposedBy)));

    public async Task ActivateCashflowPolicyAsync(Guid id, long expectedVersion, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.cashflow_policy SET status = 'active', approved_by = @by, approved_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", id), new SqlParam("ver", expectedVersion), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<FxRevaluationRunDto>> ListFxRevalsAsync(Guid? ledgerId, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, ledger_id, fiscal_period_id, reval_date, currency_code, closing_buy_rate, closing_sell_rate, posting_mode, net_gain_loss, status, journal_id, clearing_journal_id, created_by, posted_by, row_version FROM finance.fx_revaluation_run WHERE tenant_id = @tenant AND company_id = @company AND (@lid::uuid IS NULL OR ledger_id = @lid) ORDER BY created_at DESC LIMIT @lim", ReadFx, ct, C(SqlParam.Uuid("lid", ledgerId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<FxRevaluationRunDto?> GetFxRevalAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, ledger_id, fiscal_period_id, reval_date, currency_code, closing_buy_rate, closing_sell_rate, posting_mode, net_gain_loss, status, journal_id, clearing_journal_id, created_by, posted_by, row_version FROM finance.fx_revaluation_run WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadFx, ct, C(new SqlParam("id", id)));

    public Task InsertFxRevalAsync(FxRevaluationRunDto r, decimal buy, decimal sell, decimal net, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.fx_revaluation_run (tenant_id, company_id, id, ledger_id, fiscal_period_id, reval_date, currency_code, closing_buy_rate, closing_sell_rate, posting_mode, net_gain_loss, status, created_by) VALUES (@tenant, @company, @id, @lid, @pid, @dt, @cur, @br, @sr, @pm, @net, 'preview', @by)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("lid", r.LedgerId), new SqlParam("pid", r.FiscalPeriodId), new SqlParam("dt", r.RevalDate, NpgsqlDbType.Date), new SqlParam("cur", r.CurrencyCode), new SqlParam("br", buy), new SqlParam("sr", sell), new SqlParam("pm", r.PostingMode), new SqlParam("net", net), new SqlParam("by", r.CreatedBy)));

    public async Task MarkFxRevalPostedAsync(FxRevaluationRunDto r, Guid journalId, Guid? clearingJournalId, Guid postedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.fx_revaluation_run SET status = 'posted', journal_id = @jid, clearing_journal_id = @cjid, posted_by = @by, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", r.Id), new SqlParam("ver", r.Version), new SqlParam("jid", journalId), SqlParam.Uuid("cjid", clearingJournalId), new SqlParam("by", postedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static FxRevaluationRunDto ReadFx(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetFieldValue<DateOnly>(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.GetNullableGuid(10), r.GetNullableGuid(11), r.GetGuid(12), r.GetNullableGuid(13), r.GetInt64(14));
}
