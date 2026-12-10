using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

public sealed partial class FinanceExtendedStore
{
    public async Task<IReadOnlyList<InterbranchTransactionDto>> ListInterbranchAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, source_branch_id, target_branch_id, ledger_id, posting_date, tx_kind, amount, currency_code, due_from_journal_id, due_to_journal_id, reconciled, status, created_by, approved_by, row_version FROM finance.interbranch_transaction WHERE tenant_id = @tenant AND company_id = @company ORDER BY created_at DESC LIMIT @lim", ReadIb, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<InterbranchTransactionDto?> GetInterbranchAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, source_branch_id, target_branch_id, ledger_id, posting_date, tx_kind, amount, currency_code, due_from_journal_id, due_to_journal_id, reconciled, status, created_by, approved_by, row_version FROM finance.interbranch_transaction WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadIb, ct, C(new SqlParam("id", id)));

    public Task InsertInterbranchAsync(InterbranchTransactionDto t, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.interbranch_transaction (tenant_id, company_id, id, source_branch_id, target_branch_id, ledger_id, posting_date, tx_kind, amount, currency_code, status, created_by) VALUES (@tenant, @company, @id, @sb, @tb, @lid, @dt, @tk, @amt, @cur, 'posted', @by)",
            ct, C(new SqlParam("id", t.Id), new SqlParam("sb", t.SourceBranchId), new SqlParam("tb", t.TargetBranchId), new SqlParam("lid", t.LedgerId), new SqlParam("dt", t.PostingDate, NpgsqlDbType.Date), new SqlParam("tk", t.TxKind), new SqlParam("amt", amt), new SqlParam("cur", t.CurrencyCode), new SqlParam("by", t.CreatedBy)));

    public async Task ReconcileInterbranchAsync(InterbranchTransactionDto t, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.interbranch_transaction SET reconciled = true, status = 'reconciled', approved_by = @by, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", t.Id), new SqlParam("ver", t.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ReportTranslationRunDto>> ListTranslationsAsync(Guid? ledgerId, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, ledger_id, fiscal_period_id, source_currency, target_currency, closing_rate, average_rate, historical_rate, translation_equity_diff, policy_version, payload_json::text, status, created_by, approved_by, row_version FROM finance.report_translation_run WHERE tenant_id = @tenant AND company_id = @company AND (@lid::uuid IS NULL OR ledger_id = @lid) ORDER BY created_at DESC LIMIT @lim", ReadTr, ct, C(SqlParam.Uuid("lid", ledgerId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task InsertTranslationAsync(ReportTranslationRunDto r, decimal cr, decimal ar, decimal hr, decimal diff, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.report_translation_run (tenant_id, company_id, id, ledger_id, fiscal_period_id, source_currency, target_currency, closing_rate, average_rate, historical_rate, translation_equity_diff, policy_version, payload_json, status, created_by) VALUES (@tenant, @company, @id, @lid, @pid, @sc, @tc, @cr, @ar, @hr, @df, @pv, @pj::jsonb, 'calculated', @by)",
            ct, C(new SqlParam("id", r.Id), new SqlParam("lid", r.LedgerId), new SqlParam("pid", r.FiscalPeriodId), new SqlParam("sc", r.SourceCurrency), new SqlParam("tc", r.TargetCurrency), new SqlParam("cr", cr), new SqlParam("ar", ar), new SqlParam("hr", hr), new SqlParam("df", diff), new SqlParam("pv", r.PolicyVersion), new SqlParam("pj", r.PayloadJson), new SqlParam("by", r.CreatedBy)));

    private static InterbranchTransactionDto ReadIb(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetGuid(3), r.GetFieldValue<DateOnly>(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetNullableGuid(8), r.GetNullableGuid(9), r.GetBoolean(10), r.GetString(11), r.GetGuid(12), r.GetNullableGuid(13), r.GetInt64(14));
    private static ReportTranslationRunDto ReadTr(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetString(9), r.GetString(10), r.GetString(11), r.GetGuid(12), r.GetNullableGuid(13), r.GetInt64(14));
}
