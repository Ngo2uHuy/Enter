namespace Erp.Core.Modules.Finance.Contracts;

/// <summary>Khóa nguồn posting: một source/version/ledger/purpose chỉ tạo tối đa một journal hợp lệ (FIN-04, posting_source_registry).</summary>
public sealed record PostingSourceKey(string SourceType, Guid SourceId, long SourceVersion, string PostingPurpose);

/// <summary>
/// Dòng posting đã tính bằng decimal; Debit/Credit là functional amount đã làm tròn theo minor unit của ledger currency.
/// Transaction currency/rate là snapshot (quote basis explicit).
/// </summary>
public sealed record PostingLine(
    Guid AccountId,
    IReadOnlyCollection<Guid> DimensionValueIds,
    decimal Debit,
    decimal Credit,
    string? Description,
    string? TransactionCurrency = null,
    decimal? TransactionDebit = null,
    decimal? TransactionCredit = null,
    decimal? ExchangeRate = null,
    string? RateQuoteBasis = null,
    string? RateType = null,
    DateOnly? RateDate = null);

public sealed record PostingRequest(
    Guid LedgerId,
    DateOnly PostingDate,
    PostingSourceKey Source,
    string Description,
    string PolicyVersion,
    IReadOnlyList<PostingLine> Lines);

public sealed record PostingResult(Guid JournalId, string DocumentNumber, bool AlreadyPosted);

/// <summary>Kỳ đã khóa FOR SHARE trong transaction hiện hành.</summary>
public sealed record PeriodLock(Guid LedgerId, Guid FiscalPeriodId, DateOnly StartDate, DateOnly EndDate, string State);

/// <summary>
/// Posting engine dùng chung (FIN-03/04/06, subledger AR/AP/INV/CAS), chạy trong transaction nghiệp vụ của caller.
/// Lock order ARCH-TXN-05: (idempotency do runner) → <see cref="LockPeriodAsync"/> → caller khóa source document của mình →
/// <see cref="PostAsync"/> (kiểm account/dimension/cân bằng, journal + lines + balance delta + source registry + outbox,
/// cấp số từ counter là lock cuối, seal header).
/// </summary>
public interface IPostingService
{
    /// <summary>Khóa fiscal_period FOR SHARE (đóng kỳ lấy FOR UPDATE nên không race). Kỳ phải open/soft_closed.</summary>
    Task<PeriodLock> LockPeriodAsync(Guid ledgerId, DateOnly postingDate, CancellationToken cancellationToken);

    /// <summary>Yêu cầu kỳ của PostingDate đã được <see cref="LockPeriodAsync"/> trong cùng transaction.</summary>
    Task<PostingResult> PostAsync(PostingRequest request, CancellationToken cancellationToken);
}

/// <summary>Event types do Finance phát (schema version tách riêng).</summary>
public static class FinanceEventTypes
{
    public const string JournalPosted = "finance.journal.posted";
    public const string JournalAggregate = "finance.journal";
}
