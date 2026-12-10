using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Finance.Domain;

namespace Erp.Core.Modules.Finance.Application.Ports;

public sealed record LedgerInfo(Guid Id, string Code, string FunctionalCurrency, int FunctionalScale, string State);

public sealed record AccountInfo(Guid Id, string Code, bool Postable, string Status, DateOnly EffectiveFrom, DateOnly? EffectiveTo, IReadOnlyCollection<Guid> RequiredDimensionTypeIds)
{
    public bool IsUsableOn(DateOnly date) => Postable && Status == "active" && EffectiveFrom <= date && (EffectiveTo is null || EffectiveTo >= date);
}

public sealed record JournalHeaderInfo(Guid Id, Guid LedgerId, DateOnly PostingDate, JournalState State, string? DocumentNumber, long RowVersion);

public sealed record SourceRegistration(bool IsNew, Guid JournalId, DateOnly PostingDate);

/// <summary>Persistence port của aggregate Journal (Infrastructure/Modules/Finance). Khóa đúng thứ tự do caller điều phối.</summary>
public interface IJournalStore
{
    void Add(Journal journal);

    /// <summary>Đọc không khóa, không track (để lấy ledger/posting_date trước khi khóa kỳ).</summary>
    Task<JournalHeaderInfo?> GetHeaderAsync(Guid journalId, CancellationToken cancellationToken);

    /// <summary>Header <c>FOR UPDATE</c> rồi lines theo posting_date của header (partition pruning).</summary>
    Task<Journal?> LoadForUpdateAsync(Guid journalId, CancellationToken cancellationToken);

    /// <summary>Đọc aggregate không khóa (vd. tạo reversal từ bản posted bất biến).</summary>
    Task<Journal?> LoadAsync(Guid journalId, CancellationToken cancellationToken);

    Task<bool> HasActiveReversalAsync(Guid originalJournalId, CancellationToken cancellationToken);

    /// <summary>INSERT … ON CONFLICT DO NOTHING vào posting_source_registry; conflict trả journal đã đăng ký.</summary>
    Task<SourceRegistration> RegisterSourceAsync(PostingSourceKey source, Guid ledgerId, Guid journalId, DateOnly postingDate, CancellationToken cancellationToken);

    /// <summary>Append ledger_balance_delta cho từng dòng (không update dòng tổng nóng, ARCH-TXN-04).</summary>
    Task AppendBalanceDeltasAsync(Journal journal, CancellationToken cancellationToken);

    /// <summary>Chuyển approved → posted qua function SECURITY DEFINER; trigger deferred kiểm cân bằng lúc commit.</summary>
    Task SealAsync(Guid journalId, string documentNumber, Guid postedBy, DateTimeOffset postedAt, CancellationToken cancellationToken);
}

public interface ILedgerStore
{
    Task<LedgerInfo?> GetLedgerAsync(Guid ledgerId, CancellationToken cancellationToken);

    /// <summary>Đọc kỳ chứa ngày, không khóa (validate draft sớm; post vẫn khóa lại).</summary>
    Task<PeriodLock?> FindPeriodAsync(Guid ledgerId, DateOnly postingDate, CancellationToken cancellationToken);

    /// <summary><c>SELECT … FOR SHARE</c> trên fiscal_period chứa ngày (ARCH-TXN-01).</summary>
    Task<PeriodLock?> LockPeriodForShareAsync(Guid ledgerId, DateOnly postingDate, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, AccountInfo>> GetAccountsAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    /// <summary>Trả dimension type ids của từng dimension set (để kiểm dimension bắt buộc theo account).</summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyCollection<Guid>>> GetDimensionSetTypesAsync(IReadOnlyCollection<Guid> dimensionSetIds, CancellationToken cancellationToken);

    /// <summary>Kiểm value active thuộc company, mỗi type tối đa một value; get-or-create dimension_set. Rỗng → null.</summary>
    Task<Guid?> ResolveDimensionSetAsync(IReadOnlyCollection<Guid> dimensionValueIds, CancellationToken cancellationToken);
}
