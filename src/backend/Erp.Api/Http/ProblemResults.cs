using System.Globalization;
using Erp.BuildingBlocks.Errors;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Erp.Api.Http;

/// <summary>
/// RFC 9457 ProblemDetails với extension <c>code</c>, <c>correlationId</c>, <c>errors[{field,code,message}]</c> (hợp đồng web
/// src/web/erp/src/api/problem.ts). Lỗi ngoài scope trả 404, không lộ tồn tại.
/// </summary>
public static class ProblemResults
{
    public static int StatusOf(ErrorKind kind) => kind switch
    {
        ErrorKind.Validation => StatusCodes.Status422UnprocessableEntity,
        ErrorKind.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
        ErrorKind.PreconditionRequired => StatusCodes.Status428PreconditionRequired,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.Unauthenticated => StatusCodes.Status401Unauthorized,
        ErrorKind.RateLimited => StatusCodes.Status429TooManyRequests,
        _ => StatusCodes.Status500InternalServerError,
    };

    public static ProblemDetails Create(HttpContext context, int status, string code, string title, IReadOnlyList<FieldError>? errors = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Type = "https://errors.erp.local/" + code,
            Instance = context.Request.Path,
        };
        problem.Extensions["code"] = code;
        problem.Extensions["correlationId"] = context.GetCorrelationId();
        if (errors is { Count: > 0 })
        {
            problem.Extensions["errors"] = errors.Select(e => new { field = e.Field, code = e.Code, message = e.Message }).ToList();
        }

        return problem;
    }

    public static async Task WriteAsync(HttpContext context, ErpError error)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(error);
        var status = StatusOf(error.Kind);
        if (error.RetryAfter is { } retry)
        {
            context.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        await WriteAsync(context, Create(context, status, error.Code, error.Message, error.Fields)).ConfigureAwait(false);
    }

    public static Task WriteAsync(HttpContext context, ProblemDetails problem)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(problem);
        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        context.Response.Headers.CacheControl = "no-store";
        return context.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json", context.RequestAborted);
    }
}

/// <summary>Biên lỗi duy nhất: ErpException → status theo kind; lỗi binding → 400; còn lại 500 không lộ chi tiết.</summary>
public sealed partial class ErpExceptionHandler(ILogger<ErpExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        switch (exception)
        {
            case ErpException erp:
                await ProblemResults.WriteAsync(httpContext, erp.Error).ConfigureAwait(false);
                return true;
            case BadHttpRequestException bad:
                await ProblemResults.WriteAsync(
                    httpContext,
                    ProblemResults.Create(httpContext, bad.StatusCode, "platform.request.malformed", "Yêu cầu không đọc được.")).ConfigureAwait(false);
                return true;
            case OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested:
                return true;
            default:
                LogUnhandled(logger, exception, httpContext.GetCorrelationId());
                await ProblemResults.WriteAsync(
                    httpContext,
                    ProblemResults.Create(httpContext, StatusCodes.Status500InternalServerError, "platform.internal", "Lỗi hệ thống.")).ConfigureAwait(false);
                return true;
        }
    }

    [LoggerMessage(EventId = 5000, Level = LogLevel.Error, Message = "Unhandled exception (correlation {CorrelationId})")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string correlationId);
}
