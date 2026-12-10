using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Finance.Domain;
using Erp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

/// <summary>Adapter IJournalStore: EF cho aggregate, SQL hằng cho khóa/registry/delta/seal (BLUEPRINT §2.1, ARCH-TXN-01/04).</summary>
[Capability("FIN-03")]
[Capability("FIN-04")]
internal sealed class JournalStore(ErpDbContext db, IExecutionScopeAccessor scopeAccessor, IIdGenerator ids, IClock clock) : IJournalStore
{
    public void Add(Journal journal) => db.Set<Journal>().Add(journal);

    public Task<JournalHeaderInfo?> GetHeaderAsync(Guid journalId, CancellationToken cancellationToken) =>
        db.QuerySingleOrDefaultAsync(
            "SELECT id, ledger_id, posting_date, state, document_number, row_version FROM finance.journal "
            + "WHERE tenant_id = @tenant AND company_id = @company AND id = @id",
            r => new JournalHeaderInfo(
                r.GetGuid(0),
                r.GetGuid(1),
                r.GetFieldValue<DateOnly>(2),
                Enum.Parse<JournalState>(r.GetString(3), true),
                r.GetNullableString(4),
                r.GetInt64(5)),
            cancellationToken,
            Key(journalId));

    public async Task<Journal?> LoadForUpdateAsync(Guid journalId, CancellationToken cancellationToken)
    {
        var locked = await db.QuerySingleOrDefaultAsync(
            "SELECT 1 FROM finance.journal WHERE tenant_id = @tenant AND company_id = @company AND id = @id FOR UPDATE",
            r => r.GetInt32(0),
            cancellationToken,
            Key(journalId)).ConfigureAwait(false);
        return locked == 0 ? null : await LoadAsync(journalId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<Journal?> LoadAsync(Guid journalId, CancellationToken cancellationToken)
    {
        var journal = await db.Set<Journal>().SingleOrDefaultAsync(j => j.Id == journalId, cancellationToken).ConfigureAwait(false);
        if (journal is null)
        {
            return null;
        }

        // Lọc posting_date để prune partition; EF fixup gắn lines vào navigation của aggregate đang track.
        var postingDate = journal.PostingDate;
        await db.Set<JournalLine>()
            .Where(l => l.JournalId == journalId && l.PostingDate == postingDate)
            .OrderBy(l => l.LineNo)
            .LoadAsync(cancellationToken)
            .ConfigureAwait(false);
        return journal;
    }

    public async Task<bool> HasActiveReversalAsync(Guid originalJournalId, CancellationToken cancellationToken)
    {
        var found = await db.QuerySingleOrDefaultAsync(
            "SELECT 1 FROM finance.journal WHERE tenant_id = @tenant AND company_id = @company AND reversal_of_journal_id = @id "
            + "AND state NOT IN ('cancelled', 'rejected') LIMIT 1",
            r => r.GetInt32(0),
            cancellationToken,
            Key(originalJournalId)).ConfigureAwait(false);
        return found == 1;
    }

    public async Task<SourceRegistration> RegisterSourceAsync(PostingSourceKey source, Guid ledgerId, Guid journalId, DateOnly postingDate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        var scope = scopeAccessor.Current;
        SqlParam[] parameters =
        [
            new("tenant", scope.RequiredTenant.Value),
            new("company", scope.RequiredCompany.Value),
            SqlParam.Text("sourceType", source.SourceType),
            new("sourceId", source.SourceId),
            new("sourceVersion", source.SourceVersion),
            new("ledger", ledgerId),
            SqlParam.Text("purpose", source.PostingPurpose),
            new("journal", journalId),
            SqlParam.Date("postingDate", postingDate),
        ];

        var inserted = await db.QuerySingleOrDefaultAsync(
            "INSERT INTO finance.posting_source_registry "
            + "(tenant_id, company_id, source_type, source_id, source_version, ledger_id, posting_purpose, journal_id, posting_date) "
            + "VALUES (@tenant, @company, @sourceType, @sourceId, @sourceVersion, @ledger, @purpose, @journal, @postingDate) "
            + "ON CONFLICT DO NOTHING RETURNING journal_id",
            r => (Guid?)r.GetGuid(0),
            cancellationToken,
            parameters).ConfigureAwait(false);
        if (inserted is not null)
        {
            return new SourceRegistration(true, journalId, postingDate);
        }

        var existing = await db.QuerySingleOrDefaultAsync(
            "SELECT journal_id, posting_date FROM finance.posting_source_registry "
            + "WHERE tenant_id = @tenant AND company_id = @company AND source_type = @sourceType AND source_id = @sourceId "
            + "AND source_version = @sourceVersion AND ledger_id = @ledger AND posting_purpose = @purpose",
            r => new SourceRegistration(false, r.GetGuid(0), r.GetFieldValue<DateOnly>(1)),
            cancellationToken,
            parameters).ConfigureAwait(false);
        return existing ?? throw new InvalidOperationException("posting_source_registry conflict nhưng không đọc được dòng (RLS?).");
    }

    public async Task AppendBalanceDeltasAsync(Journal journal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(journal);
        var groups = journal.Lines
            .GroupBy(l => (l.AccountId, l.DimensionSetId))
            .Select(g => (g.Key.AccountId, g.Key.DimensionSetId, Debit: g.Sum(l => l.Debit), Credit: g.Sum(l => l.Credit)))
            .ToList();
        var scope = scopeAccessor.Current;

        await db.ExecuteAsync(
            "INSERT INTO finance.ledger_balance_delta "
            + "(tenant_id, company_id, id, ledger_id, fiscal_period_id, account_id, dimension_set_id, currency, posting_date, journal_id, debit, credit, created_at) "
            + "SELECT @tenant, @company, d.id, @ledger, @period, d.account_id, d.dimension_set_id, @currency, @postingDate, @journal, d.debit, d.credit, @now "
            + "FROM unnest(@ids, @accounts, @dimensionSets, @debits, @credits) AS d(id, account_id, dimension_set_id, debit, credit)",
            cancellationToken,
            new("tenant", scope.RequiredTenant.Value),
            new("company", scope.RequiredCompany.Value),
            new("ledger", journal.LedgerId),
            new("period", journal.FiscalPeriodId),
            SqlParam.Text("currency", journal.FunctionalCurrency),
            SqlParam.Date("postingDate", journal.PostingDate),
            new("journal", journal.Id),
            SqlParam.Timestamp("now", clock.UtcNow),
            new("ids", groups.Select(_ => ids.NewId()).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid),
            new("accounts", groups.Select(g => g.AccountId).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid),
            new("dimensionSets", groups.Select(g => g.DimensionSetId).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Uuid),
            new("debits", groups.Select(g => g.Debit).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Numeric),
            new("credits", groups.Select(g => g.Credit).ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Numeric)).ConfigureAwait(false);
    }

    public Task SealAsync(Guid journalId, string documentNumber, Guid postedBy, DateTimeOffset postedAt, CancellationToken cancellationToken)
    {
        var scope = scopeAccessor.Current;
        return db.ExecuteAsync(
            "SELECT finance.post_journal(@tenant, @company, @id, @documentNumber, @postedBy, @postedAt)",
            cancellationToken,
            new("tenant", scope.RequiredTenant.Value),
            new("company", scope.RequiredCompany.Value),
            new("id", journalId),
            SqlParam.Text("documentNumber", documentNumber),
            new("postedBy", postedBy),
            SqlParam.Timestamp("postedAt", postedAt));
    }

    private SqlParam[] Key(Guid journalId)
    {
        var scope = scopeAccessor.Current;
        return [new("tenant", scope.RequiredTenant.Value), new("company", scope.RequiredCompany.Value), new("id", journalId)];
    }
}
