using System.Text.Json;

namespace Erp.Core.Platform.Configuration;

/// <summary>REQ-BIZ-09: cùng danh mục locale với frontend; chỉ chuẩn hóa alias đã đăng ký.</summary>
public static class UiLocales
{
    private static readonly IReadOnlyDictionary<string, string> Aliases = ReadAliases();

    public static string Normalize(string value) => Aliases.TryGetValue(value, out var code) ? code : value;

    public static bool IsSupported(string value) => Aliases.TryGetValue(value, out var code) && value == code;

    private static Dictionary<string, string> ReadAliases()
    {
        using var stream = typeof(UiLocales).Assembly.GetManifestResourceStream("Erp.UiLocales.json")
            ?? throw new InvalidOperationException("Thiếu registry locale đã nhúng.");
        using var document = JsonDocument.Parse(stream);
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var locale in document.RootElement.EnumerateObject())
        {
            aliases.Add(locale.Name, locale.Name);
            foreach (var alias in locale.Value.GetProperty("aliases").EnumerateArray())
                aliases.Add(alias.GetString()!, locale.Name);
        }
        return aliases;
    }
}
