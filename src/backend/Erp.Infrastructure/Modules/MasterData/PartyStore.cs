using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.MasterData.Application;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.MasterData;

public sealed class PartyStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IPartyStore
{
    private const string Select = "SELECT id, code, legal_name, party_kind, is_customer, is_supplier, tax_id, national_id, address_line, admin_unit_code, status, merged_into_party_id, row_version FROM master.party WHERE tenant_id = @tenant ";

    public async Task<IReadOnlyList<PartyDto>> ListPartiesAsync(string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync(Select + "AND (@after::text IS NULL OR code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY code COLLATE \"C\" LIMIT @limit",
            ReadParty, ct, T(SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<PartyDto?> GetPartyAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(Select + "AND id = @id", ReadParty, ct, T(new SqlParam("id", id)));

    public Task InsertPartyAsync(PartyDto p, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO master.party (tenant_id, id, code, legal_name, party_kind, is_customer, is_supplier, tax_id, national_id, address_line, admin_unit_code, status) "
            + "VALUES (@tenant, @id, @code, @name, @kind, @cust, @supp, @tax, @nid, @addr, @adm, @st)",
            ct, T(new SqlParam("id", p.Id), new SqlParam("code", p.Code), new SqlParam("name", p.LegalName), new SqlParam("kind", p.PartyKind),
                new SqlParam("cust", p.IsCustomer), new SqlParam("supp", p.IsSupplier), SqlParam.Text("tax", p.TaxId), SqlParam.Text("nid", p.NationalId),
                SqlParam.Text("addr", p.AddressLine), SqlParam.Text("adm", p.AdminUnitCode), new SqlParam("st", p.Status)));

    public async Task UpdatePartyAsync(PartyDto p, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync(
            "UPDATE master.party SET code = @code, legal_name = @name, party_kind = @kind, is_customer = @cust, is_supplier = @supp, tax_id = @tax, national_id = @nid, "
            + "address_line = @addr, admin_unit_code = @adm, status = @st, updated_at = clock_timestamp(), row_version = row_version + 1 "
            + "WHERE tenant_id = @tenant AND id = @id AND row_version = @ver AND status <> 'merged'",
            ct, T(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("code", p.Code), new SqlParam("name", p.LegalName), new SqlParam("kind", p.PartyKind),
                new SqlParam("cust", p.IsCustomer), new SqlParam("supp", p.IsSupplier), SqlParam.Text("tax", p.TaxId), SqlParam.Text("nid", p.NationalId),
                SqlParam.Text("addr", p.AddressLine), SqlParam.Text("adm", p.AdminUnitCode), new SqlParam("st", p.Status))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<PartyBankAccountDto>> ListBankAccountsAsync(Guid partyId, CancellationToken ct)
        => await db.QueryAsync("SELECT id, party_id, bank_name, bank_code, account_number, account_holder, currency_code, status, proposed_by, approved_by, row_version FROM master.party_bank_account WHERE tenant_id = @tenant AND party_id = @pid ORDER BY created_at DESC LIMIT 50",
            ReadBank, ct, T(new SqlParam("pid", partyId))).ConfigureAwait(false);

    public Task<PartyBankAccountDto?> GetBankAccountAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id, party_id, bank_name, bank_code, account_number, account_holder, currency_code, status, proposed_by, approved_by, row_version FROM master.party_bank_account WHERE tenant_id = @tenant AND id = @id",
            ReadBank, ct, T(new SqlParam("id", id)));

    public Task InsertBankAccountAsync(PartyBankAccountDto b, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO master.party_bank_account (tenant_id, id, party_id, bank_name, bank_code, account_number, account_holder, currency_code, status, proposed_by) VALUES (@tenant, @id, @pid, @bn, @bc, @an, @ah, @cur, 'pending_approval', @actor)",
            ct, T(new SqlParam("id", b.Id), new SqlParam("pid", b.PartyId), new SqlParam("bn", b.BankName), SqlParam.Text("bc", b.BankCode),
                new SqlParam("an", b.AccountNumber), new SqlParam("ah", b.AccountHolder), new SqlParam("cur", b.CurrencyCode), new SqlParam("actor", b.ProposedBy)));

    public async Task ApproveBankAccountAsync(PartyBankAccountDto b, Guid approvedBy, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync("UPDATE master.party_bank_account SET status = 'active', approved_by = @app, approved_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND id = @id AND row_version = @ver AND status = 'pending_approval'",
            ct, T(new SqlParam("id", b.Id), new SqlParam("ver", b.Version), new SqlParam("app", approvedBy))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task MergePartyAsync(PartyDto src, PartyDto tgt, PartyMergeDto log, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync("UPDATE master.party SET status = 'merged', merged_into_party_id = @tgt, updated_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND id = @src AND row_version = @ver AND status <> 'merged'",
            ct, T(new SqlParam("src", src.Id), new SqlParam("tgt", tgt.Id), new SqlParam("ver", src.Version))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
        await db.ExecuteAsync("INSERT INTO master.party_merge_log (tenant_id, id, source_party_id, target_party_id, merged_by, reason, merged_at) VALUES (@tenant, @id, @src, @tgt, @actor, @reason, @at)",
            ct, T(new SqlParam("id", log.Id), new SqlParam("src", log.SourcePartyId), new SqlParam("tgt", log.TargetPartyId), new SqlParam("actor", log.MergedBy), new SqlParam("reason", log.Reason), SqlParam.Timestamp("at", log.MergedAt))).ConfigureAwait(false);
    }

    private SqlParam[] T(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    private static PartyDto ReadParty(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetBoolean(4), r.GetBoolean(5), r.GetNullableString(6), r.GetNullableString(7), r.GetNullableString(8), r.GetNullableString(9), r.GetString(10), r.GetNullableGuid(11), r.GetInt64(12));
    private static PartyBankAccountDto ReadBank(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetNullableString(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7), r.GetGuid(8), r.GetNullableGuid(9), r.GetInt64(10));
}
