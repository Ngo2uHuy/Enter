using Erp.BuildingBlocks.Errors;

namespace Erp.Core.Platform.Idempotency;

/// <summary>Kết quả durable của một request idempotent: chỉ reference/outcome, không lưu snapshot PII (ARCH-TXN-06).</summary>
public sealed record IdempotencyResult(
    int StatusCode,
    string? ResourceType,
    Guid? ResourceId,
    long? ResourceVersion,
    string? DocumentNumber,
    string? ErrorCode,
    string? ErrorKind,
    string? ErrorMessage);

public sealed record IdempotencyRequest(string Operation, string Key, string RequestHash);

public enum ClaimStatus
{
    /// <summary>Request này giữ claim (insert mới hoặc reclaim sau lease hết hạn).</summary>
    Claimed,

    /// <summary>Đã có kết quả terminal; replay sau khi kiểm quyền hiện tại.</summary>
    Replay,
}

public sealed record ClaimOutcome(ClaimStatus Status, Guid? OwnerToken, IdempotencyResult? Result, string? TerminalState);

/// <summary>
/// ARCH-TXN-06. Claim bằng transaction ngắn riêng (commit trước); transaction nghiệp vụ khóa row trước mọi business lock,
/// kiểm token/hash/status/lease và chuyển completed cùng transaction; sau rollback chỉ chủ token ghi failed/release.
/// </summary>
public interface IIdempotencyService
{
    /// <summary>Ném ErpException: 422 khi hash lệch (mọi trạng thái), 409 + Retry-After khi đang xử lý/khóa bận.</summary>
    Task<ClaimOutcome> ClaimAsync(IdempotencyRequest request, CancellationToken cancellationToken);

    /// <summary>Gọi trong transaction nghiệp vụ, trước mọi business lock. Ném claim_lost nếu token/lease không còn hợp lệ.</summary>
    Task LockOwnedAsync(IdempotencyRequest request, Guid ownerToken, CancellationToken cancellationToken);

    /// <summary>Chuyển completed + kết quả trong transaction nghiệp vụ, điều kiện token/status.</summary>
    Task CompleteAsync(IdempotencyRequest request, Guid ownerToken, IdempotencyResult result, CancellationToken cancellationToken);

    /// <summary>Transaction riêng sau rollback: ghi failed terminal cho lỗi xác định theo request.</summary>
    Task FailAsync(IdempotencyRequest request, Guid ownerToken, ErpError error, CancellationToken cancellationToken);

    /// <summary>Transaction riêng sau rollback: nhả claim cho lỗi tạm thời/quyền để retry cùng key xử lý lại.</summary>
    Task ReleaseAsync(IdempotencyRequest request, Guid ownerToken, CancellationToken cancellationToken);
}

/// <summary>Trạng thái idempotency của request hiện tại (DI scoped), do transport (filter) hoặc job runner thiết lập.</summary>
public sealed class IdempotencyContext
{
    public IdempotencyRequest? Request { get; private set; }

    public Guid? OwnerToken { get; private set; }

    /// <summary>Kết quả terminal đã lưu; handler kiểm quyền hiện tại rồi dựng lại projection theo reference.</summary>
    public IdempotencyResult? Replay { get; private set; }

    public bool Completed { get; private set; }

    public bool IsOwned => Request is not null && OwnerToken is not null && Replay is null;

    public void SetClaimed(IdempotencyRequest request, Guid ownerToken)
    {
        EnsureUnset();
        Request = request;
        OwnerToken = ownerToken;
    }

    public void SetReplay(IdempotencyRequest request, IdempotencyResult result)
    {
        EnsureUnset();
        Request = request;
        Replay = result;
    }

    public void MarkCompleted() => Completed = true;

    private void EnsureUnset()
    {
        if (Request is not null)
        {
            throw new InvalidOperationException("Idempotency context đã được thiết lập cho request này.");
        }
    }
}

/// <summary>Tiện ích cho handler: hoàn tất claim trong transaction nghiệp vụ (bắt buộc nếu request có Idempotency-Key).</summary>
public sealed class IdempotencyCompletion(IdempotencyContext context, IIdempotencyService service)
{
    public IdempotencyResult? Replay => context.Replay;

    public async Task CompleteAsync(IdempotencyResult result, CancellationToken cancellationToken)
    {
        if (!context.IsOwned)
        {
            return;
        }

        await service.CompleteAsync(context.Request!, context.OwnerToken!.Value, result, cancellationToken).ConfigureAwait(false);
        context.MarkCompleted();
    }
}
