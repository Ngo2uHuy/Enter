namespace Erp.BuildingBlocks.Errors;

/// <summary>Code lỗi nền tảng. Code là hợp đồng ổn định: chỉ thêm mới, không đổi nghĩa.</summary>
public static class PlatformErrors
{
    public static ErpError ScopeMissing(string part)
        => new("platform.scope.missing", ErrorKind.Unauthenticated, $"Thiếu execution scope ({part}).");

    public static ErpError NotFound(string resourceType)
        => new("platform.resource.not_found", ErrorKind.NotFound, $"Không tìm thấy {resourceType} trong phạm vi hiện tại.");

    public static ErpError Forbidden(string permission)
        => new("platform.authorization.forbidden", ErrorKind.Forbidden, $"Thiếu quyền {permission}.");

    public static ErpError Validation(IReadOnlyList<FieldError> fields)
        => new("platform.validation.failed", ErrorKind.Validation, "Dữ liệu không hợp lệ.", fields);

    public static ErpError InvalidField(string field, string code, string message)
        => Validation([new FieldError(field, code, message)]);

    public static ErpError VersionMismatch()
        => new("platform.concurrency.version_mismatch", ErrorKind.PreconditionFailed, "Phiên bản tài nguyên đã thay đổi (If-Match không khớp).");

    public static ErpError VersionRequired()
        => new("platform.concurrency.if_match_required", ErrorKind.PreconditionRequired, "Thiếu header If-Match.");

    public static ErpError IdempotencyKeyRequired()
        => new("platform.idempotency.key_required", ErrorKind.PreconditionRequired, "Thiếu header Idempotency-Key cho thao tác có side effect.");

    public static ErpError IdempotencyKeyInvalid()
        => InvalidField("Idempotency-Key", "platform.idempotency.key_invalid", "Idempotency-Key phải 8..128 ký tự [A-Za-z0-9-_.:].");

    public static ErpError IdempotencyHashMismatch()
        => new("platform.idempotency.request_mismatch", ErrorKind.Validation, "Idempotency-Key đã dùng với nội dung request khác.");

    public static ErpError IdempotencyInProgress(TimeSpan retryAfter)
        => new("platform.idempotency.in_progress", ErrorKind.Conflict, "Request cùng Idempotency-Key đang được xử lý.", null, retryAfter);

    public static ErpError IdempotencyClaimLost()
        => new("platform.idempotency.claim_lost", ErrorKind.Conflict, "Quyền xử lý request đã hết hạn hoặc bị chiếm lại; truy vấn trạng thái trước khi thử lại.", null, TimeSpan.FromSeconds(1));

    public static ErpError TransientConflict()
        => new("platform.concurrency.retry_exhausted", ErrorKind.Conflict, "Xung đột đồng thời; thử lại sau.", null, TimeSpan.FromSeconds(1));

    public static ErpError NumericOverflow(string field)
        => InvalidField(field, "platform.numeric.overflow", "Giá trị vượt miền decimal cho phép.");

    public static ErpError CurrencyMismatch()
        => new("platform.money.currency_mismatch", ErrorKind.Validation, "Không cộng/trừ tiền khác loại tiền tệ.");
}
