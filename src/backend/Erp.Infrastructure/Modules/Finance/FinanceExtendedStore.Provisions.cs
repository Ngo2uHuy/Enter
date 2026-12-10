using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.Finance;

public sealed partial class FinanceExtendedStore
{
    public async Task<IReadOnlyList<ProvisionEntryDto>> ListProvisionsAsync(Guid? ledgerId, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id, ledger_id, fiscal_period_id, provision_kind, basis_summary, amount, currency_code, policy_version, status, journal_id, created_by, approved_by, posted_by, row_version FROM finance.provision_entry WHERE tenant_id = @tenant AND company_id = @company AND (@lid::uuid IS NULL OR ledger_id = @lid) ORDER BY created_at DESC LIMIT @lim", ReadProv, ct, C(SqlParam.Uuid("lid", ledgerId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<ProvisionEntryDto?> GetProvisionAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, ledger_id, fiscal_period_id, provision_kind, basis_summary, amount, currency_code, policy_version, status, journal_id, created_by, approved_by, posted_by, row_version FROM finance.provision_entry WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadProv, ct, C(new SqlParam("id", id)));

    public Task InsertProvisionAsync(ProvisionEntryDto p, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.provision_entry (tenant_id, company_id, id, ledger_id, fiscal_period_id, provision_kind, basis_summary, amount, currency_code, policy_version, status, created_by) VALUES (@tenant, @company, @id, @lid, @pid, @pk, @bs, @amt, @cur, @pv, 'calculated', @by)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("lid", p.LedgerId), new SqlParam("pid", p.FiscalPeriodId), new SqlParam("pk", p.ProvisionKind), new SqlParam("bs", p.BasisSummary), new SqlParam("amt", amt), new SqlParam("cur", p.CurrencyCode), new SqlParam("pv", p.PolicyVersion), new SqlParam("by", p.CreatedBy)));

    public async Task UpdateProvisionAsync(ProvisionEntryDto p, string st, Guid? app, Guid? post, Guid? jid, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.provision_entry SET status = @st, approved_by = @ab, posted_by = @pb, journal_id = @jid, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("st", st), SqlParam.Uuid("ab", app), SqlParam.Uuid("pb", post), SqlParam.Uuid("jid", jid))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static ProvisionEntryDto ReadProv(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetString(7), r.GetString(8), r.GetNullableGuid(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetNullableGuid(12), r.GetInt64(13));
}
