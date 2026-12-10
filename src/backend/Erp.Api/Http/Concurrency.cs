using System.Globalization;
using Erp.BuildingBlocks.Errors;

namespace Erp.Api.Http;

/// <summary>Optimistic concurrency qua HTTP: ETag = <c>"&lt;row_version&gt;"</c> (strong); command sửa bản ghi bắt buộc If-Match (thiếu → 428, lệch → 412 tại domain).</summary>
public static class Concurrency
{
    public static RouteHandlerBuilder WithEntityVersion(this RouteHandlerBuilder builder, bool requiresIfMatch = false)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.WithMetadata(new EntityVersionMetadata(requiresIfMatch));
    }

    public static string ToETag(long version) => "\"" + version.ToString(CultureInfo.InvariantCulture) + "\"";

    public static void SetETag(this HttpResponse response, long version)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Headers.ETag = ToETag(version);
    }

    public static long RequireIfMatch(this HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var raw = request.Headers.IfMatch.ToString().Trim();
        if (raw.Length == 0)
        {
            throw new ErpException(PlatformErrors.VersionRequired());
        }

        // Chỉ nhận đúng một strong ETag do server cấp; "*" hay weak ETag không đủ cho ghi tài chính.
        if (raw.Length > 2 && raw[0] == '"' && raw[^1] == '"'
            && long.TryParse(raw.AsSpan(1, raw.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            && version > 0)
        {
            return version;
        }

        throw new ErpException(PlatformErrors.InvalidField("If-Match", "platform.concurrency.invalid_etag", "If-Match phải là ETag do server trả về."));
    }
}

public sealed record EntityVersionMetadata(bool RequiresIfMatch);
