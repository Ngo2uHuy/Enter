using System.Text.RegularExpressions;

namespace Erp.Api.Http;

/// <summary>X-Correlation-Id: nhận từ client nếu đúng định dạng, không thì sinh mới; luôn echo trên response (kể cả lỗi).</summary>
public static partial class Correlation
{
    public const string Header = "X-Correlation-Id";
    private const string ItemKey = "erp.correlation_id";

    public static string GetCorrelationId(this HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Items[ItemKey] as string ?? context.TraceIdentifier;
    }

    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var incoming = context.Request.Headers[Header].ToString();
            var id = incoming.Length is > 0 and <= 64 && SafeId().IsMatch(incoming) ? incoming : Guid.CreateVersion7().ToString();
            context.Items[ItemKey] = id;
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[Header] = id;
                return Task.CompletedTask;
            });
            await next(context).ConfigureAwait(false);
        });

    [GeneratedRegex("^[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeId();
}
