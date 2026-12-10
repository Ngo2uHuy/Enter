using System.Runtime.ExceptionServices;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Erp.Infrastructure.Persistence;

/// <summary>
/// Ranh giới transaction tường minh trên ErpDbContext. Thứ tự: BEGIN (interceptor set context) → khóa idempotency row đã claim
/// (trước mọi business lock) → work → SaveChanges → COMMIT. Deadlock/serialization → retry toàn transaction có giới hạn.
/// Sau rollback: lỗi xác định ghi failed terminal, lỗi tạm thời/quyền nhả claim (transaction riêng, điều kiện token).
/// Commit không rõ kết quả → không ghi failed, trả 409 để client truy vấn/retry cùng key.
/// </summary>
public sealed partial class TransactionRunner(
    ErpDbContext db,
    IdempotencyContext idempotency,
    IIdempotencyService idempotencyService,
    ILogger<TransactionRunner> logger) : ITransactionRunner
{
    private const int MaxAttempts = 3;
    private Guid? _current;

    public Guid CurrentTransactionId => _current ?? throw new InvalidOperationException("Không có transaction đang chạy.");

    public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
        => RunAsync(work, readOnly: false, cancellationToken);

    public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
        => RunAsync(work, readOnly: true, cancellationToken);

    private async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, bool readOnly, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (db.Database.CurrentTransaction is not null)
        {
            throw new InvalidOperationException("Transaction lồng nhau không được hỗ trợ: một command = một transaction.");
        }

        for (var attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();
            db.ReadOnlyTransaction = readOnly;
            IDbContextTransaction? transaction = null;
            try
            {
                transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
                _current = Guid.NewGuid();
                if (!readOnly && idempotency.IsOwned)
                {
                    await idempotencyService.LockOwnedAsync(idempotency.Request!, idempotency.OwnerToken!.Value, cancellationToken).ConfigureAwait(false);
                }

                var result = await work(cancellationToken).ConfigureAwait(false);
                if (!readOnly)
                {
                    if (idempotency.IsOwned && !idempotency.Completed)
                    {
                        throw new InvalidOperationException("Handler có Idempotency-Key phải hoàn tất idempotency trong transaction nghiệp vụ.");
                    }

                    await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }

                await CommitAsync(transaction, cancellationToken).ConfigureAwait(false);
                return result;
            }
            catch (CommitOutcomeUnknownException ex)
            {
                LogCommitUnknown(logger, ex);
                throw new ErpException(
                    new ErpError("platform.transaction.outcome_unknown", ErrorKind.Conflict, "Không xác định được kết quả commit; truy vấn trạng thái hoặc thử lại cùng Idempotency-Key.", null, TimeSpan.FromSeconds(2)),
                    ex.InnerException ?? ex);
            }
            catch (Exception ex) when (attempt < MaxAttempts && DbErrors.IsTransient(ex) && !cancellationToken.IsCancellationRequested)
            {
                await RollbackQuietlyAsync(transaction).ConfigureAwait(false);
                LogRetry(logger, attempt);
                await Task.Delay(TimeSpan.FromMilliseconds(25 * attempt * attempt), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await RollbackQuietlyAsync(transaction).ConfigureAwait(false);
                var translated = DbErrors.Translate(ex);
                if (!readOnly)
                {
                    await SettleIdempotencyAsync(translated).ConfigureAwait(false);
                }

                if (ReferenceEquals(translated, ex))
                {
                    ExceptionDispatchInfo.Capture(ex).Throw();
                }

                throw translated;
            }
            finally
            {
                _current = null;
                db.ReadOnlyTransaction = false;
                if (transaction is not null)
                {
                    await transaction.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
    }

    private static async Task CommitAsync(IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        try
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (PostgresException)
        {
            // Server từ chối commit (vd. trigger deferred kiểm cân bằng) → đã rollback, kết quả xác định.
            throw;
        }
        catch (Exception ex) when (ex is NpgsqlException or IOException or TimeoutException or OperationCanceledException)
        {
            throw new CommitOutcomeUnknownException(ex);
        }
    }

    private async Task SettleIdempotencyAsync(Exception error)
    {
        if (!idempotency.IsOwned || idempotency.Completed)
        {
            return;
        }

        db.ChangeTracker.Clear();
        try
        {
            if (error is ErpException { Error.IsTerminalForIdempotency: true } erp)
            {
                await idempotencyService.FailAsync(idempotency.Request!, idempotency.OwnerToken!.Value, erp.Error, CancellationToken.None).ConfigureAwait(false);
            }
            else
            {
                await idempotencyService.ReleaseAsync(idempotency.Request!, idempotency.OwnerToken!.Value, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException or ErpException)
        {
            // Không che lỗi gốc; claim hết lease sẽ được reclaim theo ARCH-TXN-06.
            LogSettleFailed(logger, ex);
        }
    }

    private static async Task RollbackQuietlyAsync(IDbContextTransaction? transaction)
    {
        if (transaction is null)
        {
            return;
        }

        try
        {
            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException)
        {
            // Connection hỏng: server tự rollback transaction khi phiên đóng.
        }
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Warning, Message = "Transaction retry sau deadlock/serialization failure, attempt {Attempt}")]
    private static partial void LogRetry(ILogger logger, int attempt);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Error, Message = "Commit outcome unknown")]
    private static partial void LogCommitUnknown(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "Không ghi được trạng thái idempotency sau rollback")]
    private static partial void LogSettleFailed(ILogger logger, Exception exception);

    private sealed class CommitOutcomeUnknownException(Exception inner) : Exception("Commit outcome unknown", inner);
}
