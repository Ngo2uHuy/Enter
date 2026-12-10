namespace Erp.BuildingBlocks.Errors;

/// <summary>Loại lỗi; Api map sang HTTP status theo BLUEPRINT §5.</summary>
public enum ErrorKind
{
    Validation,
    BusinessRule,
    NotFound,
    Conflict,
    PreconditionFailed,
    PreconditionRequired,
    Forbidden,
    Unauthenticated,
    RateLimited,
}

public sealed record FieldError(string Field, string Code, string Message);

/// <summary>Lỗi domain có code ổn định (hợp đồng với client), không chứa PII/payload.</summary>
public sealed record ErpError(string Code, ErrorKind Kind, string Message, IReadOnlyList<FieldError>? Fields = null, TimeSpan? RetryAfter = null)
{
    /// <summary>
    /// Lỗi xác định theo request (validation/state/version) được lưu làm kết quả idempotency terminal.
    /// Lỗi quyền/admission/tạm thời không lưu để retry cùng key sau khi điều kiện thay đổi.
    /// </summary>
    public bool IsTerminalForIdempotency => RetryAfter is null && Kind is ErrorKind.Validation or ErrorKind.BusinessRule
        or ErrorKind.NotFound or ErrorKind.Conflict or ErrorKind.PreconditionFailed;
}

public sealed class ErpException : Exception
{
    public ErpException(ErpError error)
        : base(error?.Message)
    {
        ArgumentNullException.ThrowIfNull(error);
        Error = error;
    }

    public ErpException(ErpError error, Exception innerException)
        : base(error?.Message, innerException)
    {
        ArgumentNullException.ThrowIfNull(error);
        Error = error;
    }

    public ErpError Error { get; }
}
