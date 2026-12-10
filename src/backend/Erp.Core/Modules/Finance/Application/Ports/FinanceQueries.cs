namespace Erp.Core.Modules.Finance.Application.Ports;

public sealed record JournalLineView(
    long LineNo,
    Guid AccountId,
    string AccountCode,
    Guid? DimensionSetId,
    string? Description,
    decimal Debit,
    decimal Credit,
    string TransactionCurrency,
    decimal TransactionDebit,
    decimal TransactionCredit,
    decimal ExchangeRate,
    string RateQuoteBasis,
    string? RateType,
    DateOnly? RateDate);

public sealed record JournalView(
    Guid Id,
    Guid LedgerId,
    DateOnly PostingDate,
    string JournalType,
    string State,
    string? DocumentNumber,
    string Description,
    string? Reference,
    string FunctionalCurrency,
    Guid? ReversalOfJournalId,
    string? Reason,
    decimal TotalDebit,
    decimal TotalCredit,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    Guid? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    Guid? PostedBy,
    DateTimeOffset? PostedAt,
    long Version,
    IReadOnlyList<JournalLineView> Lines,
    IReadOnlyList<JournalSourceView>? Sources = null);

public sealed record JournalSourceView(string SourceType, Guid SourceId, long SourceVersion, string PostingPurpose);

public sealed record JournalSummary(Guid Id, DateOnly PostingDate, string JournalType, string State, string? DocumentNumber, string Description, decimal TotalDebit, long Version, DateTimeOffset CreatedAt);

/// <summary>Bộ lọc allowlist; cursor keyset (created_at, id) mờ.</summary>
public sealed record JournalListQuery(string? State, DateOnly? FromDate, DateOnly? ToDate, string? Cursor, int Limit,
    Guid? LedgerId = null, Guid? AccountId = null);

public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);

public sealed record TrialBalanceQuery(Guid LedgerId, DateOnly FromDate, DateOnly ToDate, string? Cursor, int Limit);

public sealed record TrialBalanceRow(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    decimal OpeningDebit,
    decimal OpeningCredit,
    decimal PeriodDebit,
    decimal PeriodCredit,
    decimal ClosingDebit,
    decimal ClosingCredit);

public sealed record TrialBalanceTotals(decimal OpeningDebit, decimal OpeningCredit, decimal PeriodDebit, decimal PeriodCredit, decimal ClosingDebit, decimal ClosingCredit);

public sealed record TrialBalanceView(Guid LedgerId, DateOnly FromDate, DateOnly ToDate, string Currency, IReadOnlyList<TrialBalanceRow> Rows, TrialBalanceTotals Totals, string? NextCursor, DateTimeOffset AsOf);

/// <summary>Read port: projection SQL, không hydrate aggregate (BLUEPRINT §2.1). Chạy trong transaction READ ONLY.</summary>
public interface IFinanceQueries
{
    Task<JournalView?> GetJournalAsync(Guid journalId, CancellationToken cancellationToken);

    Task<Page<JournalSummary>> ListJournalsAsync(JournalListQuery query, CancellationToken cancellationToken);

    /// <summary>FIN-07: số dư từ ledger_balance_delta (append trong transaction posting nên không có độ trễ projection).</summary>
    Task<TrialBalanceView?> GetTrialBalanceAsync(TrialBalanceQuery query, CancellationToken cancellationToken);
}
