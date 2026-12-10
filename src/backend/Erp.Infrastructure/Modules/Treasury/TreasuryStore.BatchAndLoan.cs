using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Treasury.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Treasury;

public sealed partial class TreasuryStore
{
    public async Task<IReadOnlyList<PaymentBatchExportDto>> ListBatchExportsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, cash_account_id, bank_format, payment_ids, total_amount, currency_code, manifest_sha256, export_count, status, exported_by, row_version FROM treasury.payment_batch_export WHERE tenant_id = @tenant AND company_id = @company ORDER BY exported_at DESC LIMIT @lim",
            r => new PaymentBatchExportDto(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetFieldValue<Guid[]>(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetString(6), r.GetInt64(7), r.GetString(8), r.GetGuid(9), r.GetInt64(10)), ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task InsertBatchExportAsync(PaymentBatchExportDto b, decimal total, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO treasury.payment_batch_export (tenant_id, company_id, id, cash_account_id, bank_format, payment_ids, total_amount, currency_code, manifest_sha256, export_count, status, exported_by) VALUES (@tenant, @company, @id, @cid, @fmt, @pids, @tot, @cur, @sha, 1, 'exported_unpaid', @by)",
            ct, C(new SqlParam("id", b.Id), new SqlParam("cid", b.CashAccountId), new SqlParam("fmt", b.BankFormat), new SqlParam("pids", b.PaymentIds.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid), new SqlParam("tot", total), new SqlParam("cur", b.CurrencyCode), new SqlParam("sha", b.ManifestSha256), new SqlParam("by", b.ExportedBy)));

    public async Task<IReadOnlyList<BankLoanDto>> ListLoansAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, ledger_id, contract_no, lender_name, principal_amount, outstanding_principal, annual_interest_rate, day_count_basis, currency_code, start_date, maturity_date, status, created_by, approved_by, row_version FROM treasury.bank_loan WHERE tenant_id = @tenant AND company_id = @company ORDER BY start_date DESC LIMIT @lim", ReadLoan, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<BankLoanDto?> GetLoanAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, ledger_id, contract_no, lender_name, principal_amount, outstanding_principal, annual_interest_rate, day_count_basis, currency_code, start_date, maturity_date, status, created_by, approved_by, row_version FROM treasury.bank_loan WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadLoan, ct, C(new SqlParam("id", id)));
    public Task InsertLoanAsync(BankLoanDto l, decimal prin, decimal rate, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO treasury.bank_loan (tenant_id, company_id, id, ledger_id, contract_no, lender_name, principal_amount, outstanding_principal, annual_interest_rate, day_count_basis, currency_code, start_date, maturity_date, status, created_by) VALUES (@tenant, @company, @id, @lid, @no, @ln, @p, @p, @rt, @dcb, @cur, @sd, @md, 'draft', @by)",
            ct, C(new SqlParam("id", l.Id), new SqlParam("lid", l.LedgerId), new SqlParam("no", l.ContractNo), new SqlParam("ln", l.LenderName), new SqlParam("p", prin), new SqlParam("rt", rate), new SqlParam("dcb", (long)l.DayCountBasis), new SqlParam("cur", l.CurrencyCode), new SqlParam("sd", l.StartDate, NpgsqlDbType.Date), new SqlParam("md", l.MaturityDate, NpgsqlDbType.Date), new SqlParam("by", l.CreatedBy)));
    public async Task UpdateLoanAsync(BankLoanDto l, decimal outstanding, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE treasury.bank_loan SET outstanding_principal = @op, status = @st, approved_by = @ab, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", l.Id), new SqlParam("ver", l.Version), new SqlParam("op", outstanding), new SqlParam("st", l.Status), SqlParam.Uuid("ab", l.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static BankLoanDto ReadLoan(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), (int)r.GetInt64(7), r.GetString(8), r.GetFieldValue<DateOnly>(9), r.GetFieldValue<DateOnly>(10), r.GetString(11), r.GetGuid(12), r.GetNullableGuid(13), r.GetInt64(14));
}
