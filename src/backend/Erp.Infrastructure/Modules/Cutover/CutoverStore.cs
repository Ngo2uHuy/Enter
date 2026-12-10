using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Cutover.Application;
using Erp.Core.Modules.Cutover.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Cutover;

public sealed class CutoverStore(ErpDbContext db, IExecutionScopeAccessor scopes) : ICutoverStore
{
    private const string BatchSel = "SELECT id, ledger_id, cutoff_date, source_hash, revision_no, gl_total_debit, gl_total_credit, gl_journal_id, reconciled, status, prepared_by, approved_by, locked_by, locked_at, unlock_reason, row_version FROM integration.cutover_batch WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<CutoverBatchDto>> ListBatchesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(BatchSel + "ORDER BY created_at DESC LIMIT @lim", ReadBatch, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<CutoverBatchDto?> GetBatchAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(BatchSel + "AND id = @id", ReadBatch, ct, C(new SqlParam("id", id)));

    public async Task<long> GetLatestRevisionAsync(Guid ledgerId, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT coalesce(max(revision_no), 0) FROM integration.cutover_batch WHERE tenant_id = @tenant AND company_id = @company AND ledger_id = @lid", r => r.GetInt64(0), ct, C(new SqlParam("lid", ledgerId))).ConfigureAwait(false);

    public Task InsertBatchAsync(CutoverBatchDto b, decimal debit, decimal credit, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO integration.cutover_batch (tenant_id, company_id, id, ledger_id, cutoff_date, source_hash, revision_no, gl_total_debit, gl_total_credit, gl_journal_id, reconciled, status, prepared_by) VALUES (@tenant, @company, @id, @lid, @cd, @sh, @rev, @dr, @cr, @jid, false, @st, @by)",
            ct, C(new SqlParam("id", b.Id), new SqlParam("lid", b.LedgerId), new SqlParam("cd", b.CutoffDate, NpgsqlDbType.Date), new SqlParam("sh", b.SourceHash), new SqlParam("rev", b.RevisionNo), new SqlParam("dr", debit), new SqlParam("cr", credit), SqlParam.Uuid("jid", b.GlJournalId), new SqlParam("st", b.Status), new SqlParam("by", b.PreparedBy)));

    public async Task UpdateBatchAsync(CutoverBatchDto b, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE integration.cutover_batch SET reconciled = @rec, status = @st, approved_by = @app, approved_at = CASE WHEN @app IS NOT NULL AND approved_at IS NULL THEN clock_timestamp() ELSE approved_at END, locked_by = @lb, locked_at = @la, unlock_reason = @ur, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", b.Id), new SqlParam("ver", b.Version), new SqlParam("rec", b.Reconciled), new SqlParam("st", b.Status), SqlParam.Uuid("app", b.ApprovedBy), SqlParam.Uuid("lb", b.LockedBy), new SqlParam("la", b.LockedAt, NpgsqlDbType.TimestampTz), SqlParam.Text("ur", b.UnlockReason))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<CutoverDetailItemDto>> ListDetailsAsync(Guid batchId, CancellationToken ct)
        => await db.QueryAsync("SELECT id, batch_id, subledger_kind, control_account_code, party_or_item_ref, quantity, amount, currency_code, row_version FROM integration.cutover_detail_item WHERE tenant_id = @tenant AND company_id = @company AND batch_id = @bid ORDER BY subledger_kind, control_account_code",
            r => new CutoverDetailItemDto(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetInt64(8)),
            ct, C(new SqlParam("bid", batchId))).ConfigureAwait(false);

    public Task InsertDetailAsync(CutoverDetailItemDto i, decimal qty, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO integration.cutover_detail_item (tenant_id, company_id, id, batch_id, subledger_kind, control_account_code, party_or_item_ref, quantity, amount, currency_code) VALUES (@tenant, @company, @id, @bid, @sk, @acc, @ref, @q, @a, @cur)",
            ct, C(new SqlParam("id", i.Id), new SqlParam("bid", i.BatchId), new SqlParam("sk", i.SubledgerKind), new SqlParam("acc", i.ControlAccountCode), new SqlParam("ref", i.PartyOrItemRef), new SqlParam("q", qty), new SqlParam("a", amt), new SqlParam("cur", i.CurrencyCode)));

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static CutoverBatchDto ReadBatch(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetFieldValue<DateOnly>(2), r.GetString(3), r.GetInt64(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetNullableGuid(7), r.GetBoolean(8), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetNullableGuid(12), r.IsDBNull(13) ? null : r.GetFieldValue<DateTimeOffset>(13), r.IsDBNull(14) ? null : r.GetString(14), r.GetInt64(15));
}

public static class CutoverInfrastructureModule
{
    public static IServiceCollection AddCutoverModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, CutoverPermissionModule>();
        services.AddScoped<ICutoverStore, CutoverStore>();
        services.AddScoped<CutoverAdministration>();
        return services;
    }
}
