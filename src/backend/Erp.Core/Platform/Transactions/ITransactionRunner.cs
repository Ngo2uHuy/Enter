namespace Erp.Core.Platform.Transactions;

/// <summary>
/// Ranh giới transaction tường minh của một command/query (BLUEPRINT §4, ARCH §3.5). Triển khai trên ErpDbContext duy nhất:
/// mở transaction, interceptor set tenant context transaction-local, khóa idempotency row đã claim trước mọi business lock,
/// SaveChanges + commit; retry toàn transaction khi deadlock/serialization failure.
/// </summary>
public interface ITransactionRunner
{
    /// <summary>Id của attempt transaction đang chạy (đổi mỗi lần retry); ném lỗi nếu không có transaction.</summary>
    Guid CurrentTransactionId { get; }

    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken);

    /// <summary>Transaction READ ONLY cho query; không có đường đọc ngoài transaction.</summary>
    Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken);
}

/// <summary>ErpDbContext chính là unit-of-work; interface chỉ để Core flush thay đổi trước bước SQL cần thấy dữ liệu đó.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
