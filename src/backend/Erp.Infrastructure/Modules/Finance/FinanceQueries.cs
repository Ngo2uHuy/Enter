using System.Buffers.Text;
using System.Globalization;
using System.Text;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Finance;

/// <summary>Read model SQL (BLUEPRINT §2.1): không hydrate aggregate; mọi query company-scoped, keyset pagination.</summary>
[Capability("FIN-03")]
[Capability("FIN-07")]
internal sealed class FinanceQueries(ErpDbContext db, IExecutionScopeAccessor scopeAccessor, IClock clock) : IFinanceQueries
{
    public async Task<JournalView?> GetJournalAsync(Guid journalId, CancellationToken cancellationToken)
    {
        var header = await db.QuerySingleOrDefaultAsync(
            "SELECT id, ledger_id, posting_date, journal_type, state, document_number, description, reference, functional_currency, "
            + "reversal_of_journal_id, reason, created_by, created_at, approved_by, approved_at, posted_by, posted_at, row_version "
            + "FROM finance.journal WHERE tenant_id = @tenant AND company_id = @company AND id = @id",
            r => new
            {
                Id = r.GetGuid(0),
                LedgerId = r.GetGuid(1),
                PostingDate = r.GetFieldValue<DateOnly>(2),
                JournalType = r.GetString(3),
                State = r.GetString(4),
                DocumentNumber = r.GetNullableString(5),
                Description = r.GetString(6),
                Reference = r.GetNullableString(7),
                Currency = r.GetString(8),
                ReversalOf = r.GetNullableGuid(9),
                Reason = r.GetNullableString(10),
                CreatedBy = r.GetGuid(11),
                CreatedAt = r.GetFieldValue<DateTimeOffset>(12),
                ApprovedBy = r.GetNullableGuid(13),
                ApprovedAt = r.GetNullableTimestamp(14),
                PostedBy = r.GetNullableGuid(15),
                PostedAt = r.GetNullableTimestamp(16),
                Version = r.GetInt64(17),
            },
            cancellationToken,
            [.. Scope(), new("id", journalId)]).ConfigureAwait(false);
        if (header is null)
        {
            return null;
        }

        var lines = await db.QueryAsync(
            "SELECT l.line_no, l.account_id, a.code, l.dimension_set_id, l.description, l.debit, l.credit, l.transaction_currency, "
            + "l.transaction_debit, l.transaction_credit, l.exchange_rate, l.rate_quote_basis, l.rate_type, l.rate_date "
            + "FROM finance.journal_line l "
            + "JOIN finance.account a ON a.tenant_id = l.tenant_id AND a.company_id = l.company_id AND a.id = l.account_id "
            + "WHERE l.tenant_id = @tenant AND l.company_id = @company AND l.posting_date = @postingDate AND l.journal_id = @id "
            + "ORDER BY l.line_no",
            r => new JournalLineView(
                r.GetInt64(0),
                r.GetGuid(1),
                r.GetString(2),
                r.GetNullableGuid(3),
                r.GetNullableString(4),
                r.GetDecimal(5),
                r.GetDecimal(6),
                r.GetString(7),
                r.GetDecimal(8),
                r.GetDecimal(9),
                r.GetDecimal(10),
                r.GetString(11),
                r.GetNullableString(12),
                r.GetNullableDate(13)),
            cancellationToken,
            [.. Scope(), new("id", journalId), SqlParam.Date("postingDate", header.PostingDate)]).ConfigureAwait(false);

        var sources = await db.QueryAsync(
            "SELECT source_type, source_id, source_version, posting_purpose FROM finance.posting_source_registry "
            + "WHERE tenant_id = @tenant AND company_id = @company AND journal_id = @id AND ledger_id = @ledger AND posting_date = @postingDate "
            + "ORDER BY source_type, source_id, source_version, posting_purpose",
            r => new JournalSourceView(r.GetString(0), r.GetGuid(1), r.GetInt64(2), r.GetString(3)),
            cancellationToken,
            [.. Scope(), new("id", journalId), new("ledger", header.LedgerId), SqlParam.Date("postingDate", header.PostingDate)]).ConfigureAwait(false);

        return new JournalView(
            header.Id,
            header.LedgerId,
            header.PostingDate,
            header.JournalType,
            header.State,
            header.DocumentNumber,
            header.Description,
            header.Reference,
            header.Currency,
            header.ReversalOf,
            header.Reason,
            lines.Sum(l => l.Debit),
            lines.Sum(l => l.Credit),
            header.CreatedBy,
            header.CreatedAt,
            header.ApprovedBy,
            header.ApprovedAt,
            header.PostedBy,
            header.PostedAt,
            header.Version,
            lines,
            sources);
    }

    public async Task<Page<JournalSummary>> ListJournalsAsync(JournalListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (cursorAt, cursorId) = DecodeJournalCursor(query.Cursor);
        var rows = await db.QueryAsync(
            "SELECT j.id, j.posting_date, j.journal_type, j.state, j.document_number, j.description, "
            + "coalesce((SELECT sum(l.debit) FROM finance.journal_line l WHERE l.tenant_id = j.tenant_id AND l.company_id = j.company_id "
            + "AND l.posting_date = j.posting_date AND l.journal_id = j.id), 0), j.row_version, j.created_at "
            + "FROM finance.journal j "
            + "WHERE j.tenant_id = @tenant AND j.company_id = @company "
            + "AND (@state IS NULL OR j.state = @state) "
            + "AND (@ledger IS NULL OR j.ledger_id = @ledger) "
            + "AND (@account IS NULL OR EXISTS (SELECT 1 FROM finance.journal_line al "
            + "WHERE al.tenant_id = j.tenant_id AND al.company_id = j.company_id AND al.journal_id = j.id "
            + "AND al.posting_date = j.posting_date AND al.ledger_id = j.ledger_id AND al.account_id = @account)) "
            + "AND (@fromDate IS NULL OR j.posting_date >= @fromDate) AND (@toDate IS NULL OR j.posting_date <= @toDate) "
            + "AND (@cursorAt IS NULL OR (j.created_at, j.id) < (@cursorAt, @cursorId)) "
            + "ORDER BY j.created_at DESC, j.id DESC LIMIT @take",
            r => new JournalSummary(
                r.GetGuid(0),
                r.GetFieldValue<DateOnly>(1),
                r.GetString(2),
                r.GetString(3),
                r.GetNullableString(4),
                r.GetString(5),
                r.GetDecimal(6),
                r.GetInt64(7),
                r.GetFieldValue<DateTimeOffset>(8)),
            cancellationToken,
            [
                .. Scope(),
                SqlParam.Text("state", query.State),
                SqlParam.Uuid("ledger", query.LedgerId),
                SqlParam.Uuid("account", query.AccountId),
                SqlParam.Date("fromDate", query.FromDate),
                SqlParam.Date("toDate", query.ToDate),
                SqlParam.Timestamp("cursorAt", cursorAt),
                SqlParam.Uuid("cursorId", cursorId),
                new("take", query.Limit + 1, NpgsqlDbType.Integer),
            ]).ConfigureAwait(false);

        string? next = null;
        if (rows.Count > query.Limit)
        {
            rows.RemoveAt(rows.Count - 1);
            var last = rows[^1];
            next = Encode(string.Create(CultureInfo.InvariantCulture, $"{last.CreatedAt.UtcTicks}|{last.Id:N}"));
        }

        return new Page<JournalSummary>(rows, next);
    }

    public async Task<TrialBalanceView?> GetTrialBalanceAsync(TrialBalanceQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var currency = await db.QuerySingleOrDefaultAsync(
            "SELECT functional_currency FROM finance.ledger WHERE tenant_id = @tenant AND company_id = @company AND id = @ledger",
            r => r.GetString(0),
            cancellationToken,
            [.. Scope(), new("ledger", query.LedgerId)]).ConfigureAwait(false);
        if (currency is null)
        {
            return null;
        }

        var afterCode = query.Cursor is null ? null : Decode(query.Cursor);
        SqlParam[] parameters =
        [
            .. Scope(),
            new("ledger", query.LedgerId),
            SqlParam.Date("fromDate", query.FromDate),
            SqlParam.Date("toDate", query.ToDate),
            SqlParam.Text("afterCode", afterCode),
            new("take", query.Limit + 1, NpgsqlDbType.Integer),
        ];

        // Opening/closing netted theo tài khoản (dư Nợ hoặc dư Có); tổng tính trên toàn bộ tài khoản, không theo trang.
        var rows = await db.QueryAsync(
            TrialBalanceCte
            + "SELECT a.id, a.code, a.name, greatest(b.opening, 0), greatest(-b.opening, 0), b.period_debit, b.period_credit, "
            + "greatest(b.opening + b.period_debit - b.period_credit, 0), greatest(-(b.opening + b.period_debit - b.period_credit), 0) "
            + "FROM balances b JOIN finance.account a ON a.tenant_id = @tenant AND a.company_id = @company AND a.id = b.account_id "
            + "WHERE (@afterCode IS NULL OR a.code > @afterCode) ORDER BY a.code LIMIT @take",
            r => new TrialBalanceRow(
                r.GetGuid(0),
                r.GetString(1),
                r.GetString(2),
                r.GetDecimal(3),
                r.GetDecimal(4),
                r.GetDecimal(5),
                r.GetDecimal(6),
                r.GetDecimal(7),
                r.GetDecimal(8)),
            cancellationToken,
            parameters).ConfigureAwait(false);

        var totals = await db.QuerySingleOrDefaultAsync(
            TrialBalanceCte
            + "SELECT coalesce(sum(greatest(opening, 0)), 0), coalesce(sum(greatest(-opening, 0)), 0), "
            + "coalesce(sum(period_debit), 0), coalesce(sum(period_credit), 0), "
            + "coalesce(sum(greatest(opening + period_debit - period_credit, 0)), 0), "
            + "coalesce(sum(greatest(-(opening + period_debit - period_credit), 0)), 0) FROM balances",
            r => new TrialBalanceTotals(r.GetDecimal(0), r.GetDecimal(1), r.GetDecimal(2), r.GetDecimal(3), r.GetDecimal(4), r.GetDecimal(5)),
            cancellationToken,
            parameters).ConfigureAwait(false);

        string? next = null;
        if (rows.Count > query.Limit)
        {
            rows.RemoveAt(rows.Count - 1);
            next = Encode(rows[^1].AccountCode);
        }

        return new TrialBalanceView(
            query.LedgerId,
            query.FromDate,
            query.ToDate,
            currency,
            rows,
            totals ?? new TrialBalanceTotals(0, 0, 0, 0, 0, 0),
            next,
            clock.UtcNow);
    }

    private const string TrialBalanceCte =
        "WITH balances AS ("
        + "SELECT d.account_id, "
        + "coalesce(sum(d.debit - d.credit) FILTER (WHERE d.posting_date < @fromDate), 0) AS opening, "
        + "coalesce(sum(d.debit) FILTER (WHERE d.posting_date >= @fromDate), 0) AS period_debit, "
        + "coalesce(sum(d.credit) FILTER (WHERE d.posting_date >= @fromDate), 0) AS period_credit "
        + "FROM finance.ledger_balance_delta d "
        + "WHERE d.tenant_id = @tenant AND d.company_id = @company AND d.ledger_id = @ledger AND d.posting_date <= @toDate "
        + "GROUP BY d.account_id) ";

    private static (DateTimeOffset? At, Guid? Id) DecodeJournalCursor(string? cursor)
    {
        if (cursor is null)
        {
            return (null, null);
        }

        var parts = Decode(cursor).Split('|');
        if (parts.Length == 2
            && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            && ticks is > 0 and <= 3155378975999999999
            && Guid.TryParseExact(parts[1], "N", out var id))
        {
            return (new DateTimeOffset(ticks, TimeSpan.Zero), id);
        }

        throw new ErpException(PlatformErrors.InvalidField("cursor", "platform.cursor.invalid", "Cursor không hợp lệ."));
    }

    private static string Encode(string value) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(value));

    private static string Decode(string cursor)
    {
        try
        {
            return Encoding.UTF8.GetString(Base64Url.DecodeFromChars(cursor));
        }
        catch (FormatException)
        {
            throw new ErpException(PlatformErrors.InvalidField("cursor", "platform.cursor.invalid", "Cursor không hợp lệ."));
        }
    }

    private SqlParam[] Scope()
    {
        var scope = scopeAccessor.Current;
        return [new("tenant", scope.RequiredTenant.Value), new("company", scope.RequiredCompany.Value)];
    }
}
