using Erp.BuildingBlocks.Errors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Erp.Infrastructure.Persistence;

/// <summary>
/// Dịch lỗi PostgreSQL sang ErpError ổn định, không lộ tên constraint/dữ liệu tenant khác (ARCH §3.9).
/// SQLSTATE lớp ER do trigger/function ERP raise: MESSAGE là code nghiệp vụ.
/// </summary>
internal static class DbErrors
{
    public static bool IsTransient(Exception exception)
        => Find(exception) is { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected };

    public static Exception Translate(Exception exception)
    {
        if (exception is ErpException)
        {
            return exception;
        }

        if (exception is DbUpdateConcurrencyException)
        {
            return new ErpException(PlatformErrors.VersionMismatch(), exception);
        }

        var pg = Find(exception);
        if (pg is null)
        {
            return exception;
        }

        if (pg.SqlState.StartsWith("ER", StringComparison.Ordinal) && pg.SqlState.Length == 5)
        {
            var kind = pg.SqlState[2] switch
            {
                'C' => ErrorKind.Conflict,
                'N' => ErrorKind.NotFound,
                _ => ErrorKind.BusinessRule,
            };
            return new ErpException(new ErpError(pg.MessageText, kind, pg.MessageText), exception);
        }

        var error = pg.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => new ErpError("platform.constraint.unique_violation", ErrorKind.Conflict, "Dữ liệu trùng với bản ghi đã có."),
            PostgresErrorCodes.ForeignKeyViolation => new ErpError("platform.constraint.reference_invalid", ErrorKind.Validation, "Tham chiếu không hợp lệ trong phạm vi hiện tại."),
            PostgresErrorCodes.CheckViolation => new ErpError("platform.constraint.check_failed", ErrorKind.Validation, "Dữ liệu vi phạm ràng buộc."),
            PostgresErrorCodes.NotNullViolation => new ErpError("platform.constraint.required", ErrorKind.Validation, "Thiếu dữ liệu bắt buộc."),
            PostgresErrorCodes.NumericValueOutOfRange => PlatformErrors.NumericOverflow("amount"),
            // RLS WITH CHECK/quyền: không xác nhận resource tồn tại ngoài scope.
            PostgresErrorCodes.InsufficientPrivilege => PlatformErrors.NotFound("resource"),
            PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.QueryCanceled => PlatformErrors.TransientConflict(),
            PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected => PlatformErrors.TransientConflict(),
            _ => null,
        };
        return error is null ? exception : new ErpException(error, exception);
    }

    private static PostgresException? Find(Exception? exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
        {
            if (e is PostgresException pg)
            {
                return pg;
            }
        }

        return null;
    }
}
