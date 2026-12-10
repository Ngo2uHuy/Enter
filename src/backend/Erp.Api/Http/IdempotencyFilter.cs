using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Idempotency;

namespace Erp.Api.Http;

/// <summary>
/// ARCH-TXN-06 ở biên HTTP: bắt buộc <c>Idempotency-Key</c>, hash = SHA-256(method, path đã resolve, JSON body chuẩn hóa),
/// claim trong transaction ngắn riêng trước handler. Lỗi thoát ra trước khi handler hoàn tất → failed (terminal) hoặc nhả claim.
/// </summary>
public sealed partial class IdempotencyFilter(string operation) : IEndpointFilter
{
    public const string Header = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotency-Replayed";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var http = context.HttpContext;
        var key = http.Request.Headers[Header].ToString();
        if (key.Length == 0)
        {
            throw new ErpException(PlatformErrors.IdempotencyKeyRequired());
        }

        if (!KeyFormat().IsMatch(key))
        {
            throw new ErpException(PlatformErrors.IdempotencyKeyInvalid());
        }

        var services = http.RequestServices;
        var service = services.GetRequiredService<IIdempotencyService>();
        var state = services.GetRequiredService<IdempotencyContext>();
        var request = new IdempotencyRequest(operation, key, await ComputeHashAsync(http.Request).ConfigureAwait(false));

        var claim = await service.ClaimAsync(request, http.RequestAborted).ConfigureAwait(false);
        if (claim.Status == ClaimStatus.Replay)
        {
            state.SetReplay(request, claim.Result!);
            http.Response.Headers[ReplayedHeader] = "true";
            return await next(context).ConfigureAwait(false);
        }

        state.SetClaimed(request, claim.OwnerToken!.Value);
        try
        {
            return await next(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Runner đã settle nếu lỗi xảy ra trong transaction; Fail/Release có điều kiện status nên gọi lại là no-op.
            if (state.IsOwned && !state.Completed)
            {
                if (ex is ErpException { Error.IsTerminalForIdempotency: true } erp)
                {
                    await service.FailAsync(request, claim.OwnerToken.Value, erp.Error, CancellationToken.None).ConfigureAwait(false);
                }
                else
                {
                    await service.ReleaseAsync(request, claim.OwnerToken.Value, CancellationToken.None).ConfigureAwait(false);
                }
            }

            throw;
        }
    }

    private static async Task<string> ComputeHashAsync(HttpRequest request)
    {
        using var buffer = new MemoryStream();
        await using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartArray();
            writer.WriteStringValue(request.Method);
            writer.WriteStringValue(request.Path.Value);
            if (request.ContentLength is > 0 || request.Headers.TransferEncoding.Count > 0)
            {
                request.Body.Position = 0;
                using var document = await JsonDocument.ParseAsync(request.Body, default, request.HttpContext.RequestAborted).ConfigureAwait(false);
                request.Body.Position = 0;
                WriteCanonical(writer, document.RootElement);
            }
            else
            {
                writer.WriteNullValue();
            }

            writer.WriteEndArray();
        }

        return Convert.ToHexStringLower(SHA256.HashData(buffer.ToArray()));
    }

    /// <summary>Key sắp xếp ordinal, số giữ nguyên text (không qua double) để hash ổn định với decimal-as-string.</summary>
    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteCanonical(writer, property.Value);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteCanonical(writer, item);
                }

                writer.WriteEndArray();
                break;
            case JsonValueKind.Number:
                writer.WriteRawValue(element.GetRawText(), skipInputValidation: true);
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{8,128}$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyFormat();
}

public static class IdempotencyEndpointExtensions
{
    /// <summary>Gắn filter idempotency; <paramref name="operation"/> ổn định theo use case (vd. <c>finance.journal.post</c>).</summary>
    public static RouteHandlerBuilder RequireIdempotency(this RouteHandlerBuilder builder, string operation)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder
            .AddEndpointFilter(new IdempotencyFilter(operation))
            .WithMetadata(new IdempotencyMetadata(operation));
    }
}

public sealed record IdempotencyMetadata(string Operation);

/// <summary>Buffer body JSON để filter đọc lại sau model binding (giới hạn kích thước do Kestrel MaxRequestBodySize).</summary>
public static class RequestBuffering
{
    public static IApplicationBuilder UseJsonRequestBuffering(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (context.Request.HasJsonContentType())
            {
                context.Request.EnableBuffering();
            }

            return next(context);
        });
}
