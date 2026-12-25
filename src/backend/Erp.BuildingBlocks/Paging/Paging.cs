using System.Globalization;
using System.Text;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;

namespace Erp.BuildingBlocks.Paging;

/// <summary>
/// Yêu cầu trang server-side (EXPERIENCE §4.3): mặc định 50 dòng, tối đa 100; cursor keyset mờ; tìm kiếm tiền tố allowlist.
/// </summary>
public sealed record PageRequest(int Limit, string? Cursor, string? Search)
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 100;
    public const int MaxSearchLength = 64;

    public static PageRequest Create(int? limit, string? cursor, string? q)
        => new(Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit), string.IsNullOrWhiteSpace(cursor) ? null : cursor.Trim(), NormalizeSearch(q));

    /// <summary>Mẫu LIKE tiền tố đã escape ký tự đại diện (dùng với ILIKE, escape mặc định '\').</summary>
    public string? SearchPrefixPattern => Search is null ? null : EscapeLike(Search) + "%";

    /// <summary>Số dòng truy vấn thực tế (Limit + 1) để biết còn trang sau.</summary>
    public int FetchLimit => Limit + 1;

    private static string? NormalizeSearch(string? q)
    {
        if (string.IsNullOrWhiteSpace(q)) return null;
        var t = q.Trim();
        if (t.Length > MaxSearchLength)
        {
            throw new ErpException(PlatformErrors.InvalidField("q", "platform.paging.search_too_long", $"Từ khóa tìm kiếm tối đa {MaxSearchLength} ký tự."));
        }

        return t;
    }

    private static string EscapeLike(string value)
        => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
}

/// <summary>Kết quả trang: <c>{ items, nextCursor }</c>; nextCursor null khi hết dữ liệu.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, string? NextCursor);

/// <summary>Cursor keyset mờ = base64url(JSON mảng chuỗi). Không chứa tenant/company; server luôn lọc lại theo scope.</summary>
public static class KeysetCursor
{
    public static string Encode(params string[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var json = JsonSerializer.SerializeToUtf8Bytes(values);
        return Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Giải mã cursor; null khi không có cursor; lỗi validation khi sai định dạng hoặc sai số phần.</summary>
    public static string[]? Decode(string? cursor, int expectedParts)
    {
        if (string.IsNullOrWhiteSpace(cursor)) return null;
        try
        {
            var b64 = cursor.Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + ((4 - (b64.Length % 4)) % 4), '=');
            var parts = JsonSerializer.Deserialize<string[]>(Convert.FromBase64String(b64));
            if (parts is null || parts.Length != expectedParts) throw Invalid();
            return parts;
        }
        catch (FormatException)
        {
            throw Invalid();
        }
        catch (JsonException)
        {
            throw Invalid();
        }
    }

    public static string EncodeTimeId(DateTimeOffset createdAt, Guid id)
        => Encode(createdAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture), id.ToString("D"));

    /// <summary>Cursor (created_at, id) cho danh sách ORDER BY created_at DESC, id DESC.</summary>
    public static (DateTimeOffset? CreatedAt, Guid? Id) DecodeTimeId(string? cursor)
    {
        var p = Decode(cursor, 2);
        if (p is null) return (null, null);
        if (!DateTimeOffset.TryParse(p[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var ts) || !Guid.TryParse(p[1], out var id))
        {
            throw Invalid();
        }

        return (ts, id);
    }

    public static string EncodeTextId(string key, Guid id) => Encode(key, id.ToString("D"));

    /// <summary>Cursor (khóa text, id) cho danh sách sắp theo mã/ngày dạng text.</summary>
    public static (string? Key, Guid? Id) DecodeTextId(string? cursor)
    {
        var p = Decode(cursor, 2);
        if (p is null) return (null, null);
        if (!Guid.TryParse(p[1], out var id)) throw Invalid();
        return (p[0], id);
    }

    private static ErpException Invalid()
        => new(PlatformErrors.InvalidField("cursor", "platform.paging.cursor_invalid", "Cursor phân trang không hợp lệ hoặc đã hết hạn; tải lại trang đầu."));
}

/// <summary>Dựng <see cref="PagedResult{T}"/> từ danh sách đã đọc với Limit + 1 dòng.</summary>
public static class PageBuilder
{
    public static PagedResult<T> Build<TRow, T>(IReadOnlyList<TRow> rows, PageRequest page, Func<TRow, T> item, Func<TRow, string> cursorOf)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(cursorOf);
        var hasMore = rows.Count > page.Limit;
        var take = hasMore ? page.Limit : rows.Count;
        var items = new List<T>(take);
        for (var i = 0; i < take; i++) items.Add(item(rows[i]));
        return new PagedResult<T>(items, hasMore ? cursorOf(rows[take - 1]) : null);
    }
}
