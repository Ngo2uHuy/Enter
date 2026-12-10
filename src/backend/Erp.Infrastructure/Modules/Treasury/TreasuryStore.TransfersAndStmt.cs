using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Treasury.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Treasury;

public sealed partial class TreasuryStore
{
    public async Task<IReadOnlyList<CashTransferDto>> ListTransfersAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, ledger_id, source_account_id, target_account_id, transfer_date, amount, fee_amount, currency_code, state, journal_id, created_by, approved_by, row_version FROM treasury.cash_transfer WHERE tenant_id = @tenant AND company_id = @company ORDER BY transfer_date DESC LIMIT @lim", ReadTrf, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CashTransferDto?> GetTransferAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, ledger_id, source_account_id, target_account_id, transfer_date, amount, fee_amount, currency_code, state, journal_id, created_by, approved_by, row_version FROM treasury.cash_transfer WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadTrf, ct, C(new SqlParam("id", id)));
    public Task InsertTransferAsync(CashTransferDto t, decimal amt, decimal fee, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO treasury.cash_transfer (tenant_id, company_id, id, ledger_id, source_account_id, target_account_id, transfer_date, amount, fee_amount, currency_code, state, created_by) VALUES (@tenant, @company, @id, @lid, @sa, @ta, @dt, @amt, @fee, @cur, 'draft', @by)",
            ct, C(new SqlParam("id", t.Id), new SqlParam("lid", t.LedgerId), new SqlParam("sa", t.SourceAccountId), new SqlParam("ta", t.TargetAccountId), new SqlParam("dt", t.TransferDate, NpgsqlDbType.Date), new SqlParam("amt", amt), new SqlParam("fee", fee), new SqlParam("cur", t.CurrencyCode), new SqlParam("by", t.CreatedBy)));
    public async Task UpdateTransferAsync(CashTransferDto t, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE treasury.cash_transfer SET state = @st, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", t.Id), new SqlParam("ver", t.Version), new SqlParam("st", t.State), SqlParam.Uuid("ab", t.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<BankStatementLineDto>> ListStatementLinesAsync(Guid? cashAccountId, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, cash_account_id, statement_date, bank_ref, description, amount, currency_code, line_hash, matched_payment_id, reconciled, row_version FROM treasury.bank_statement_line WHERE tenant_id = @tenant AND company_id = @company AND (@cid::uuid IS NULL OR cash_account_id = @cid) ORDER BY statement_date DESC LIMIT @lim", ReadStmt, ct, C(SqlParam.Uuid("cid", cashAccountId), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<BankStatementLineDto?> GetStatementLineAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, cash_account_id, statement_date, bank_ref, description, amount, currency_code, line_hash, matched_payment_id, reconciled, row_version FROM treasury.bank_statement_line WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadStmt, ct, C(new SqlParam("id", id)));
    public Task InsertStatementLineAsync(BankStatementLineDto l, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO treasury.bank_statement_line (tenant_id, company_id, id, cash_account_id, statement_date, bank_ref, description, amount, currency_code, line_hash) VALUES (@tenant, @company, @id, @cid, @dt, @ref, @desc, @amt, @cur, @h)",
            ct, C(new SqlParam("id", l.Id), new SqlParam("cid", l.CashAccountId), new SqlParam("dt", l.StatementDate, NpgsqlDbType.Date), new SqlParam("ref", l.BankRef), new SqlParam("desc", l.Description), new SqlParam("amt", amt), new SqlParam("cur", l.CurrencyCode), new SqlParam("h", l.LineHash)));
    public async Task UpdateStatementLineAsync(BankStatementLineDto l, Guid? reconciledBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE treasury.bank_statement_line SET matched_payment_id = @mp, reconciled = @rec, reconciled_by = @rb, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", l.Id), new SqlParam("ver", l.Version), SqlParam.Uuid("mp", l.MatchedPaymentId), new SqlParam("rec", l.Reconciled), SqlParam.Uuid("rb", reconciledBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static CashTransferDto ReadTrf(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetGuid(3), r.GetFieldValue<DateOnly>(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetString(8), r.GetNullableGuid(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
    private static BankStatementLineDto ReadStmt(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetFieldValue<DateOnly>(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetString(7), r.GetNullableGuid(8), r.GetBoolean(9), r.GetInt64(10));
}
