using System.Globalization;
using Erp.BuildingBlocks.Errors;

namespace Erp.BuildingBlocks.Numerics;

/// <summary>
/// API truyền decimal dưới dạng string (BLUEPRINT §3); parse bằng đường decimal-safe, invariant culture,
/// không exponent/khoảng trắng/dấu phân tách hàng nghìn.
/// </summary>
public static class DecimalText
{
    private const NumberStyles Style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    public static decimal Parse(string? text, string field, int maxScale, int maxIntegerDigits = 20)
    {
        if (!TryParse(text, maxScale, maxIntegerDigits, out var value))
        {
            throw new ErpException(PlatformErrors.InvalidField(
                field,
                "platform.decimal.invalid",
                $"Phải là chuỗi số thập phân, tối đa {maxIntegerDigits} chữ số nguyên và {maxScale} chữ số thập phân."));
        }

        return value;
    }

    public static bool TryParse(string? text, int maxScale, int maxIntegerDigits, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrEmpty(text) || text.Length > 64 || !decimal.TryParse(text, Style, CultureInfo.InvariantCulture, out var parsed))
        {
            return false;
        }

        var digits = text.TrimStart('-', '+');
        var dot = digits.IndexOf('.', StringComparison.Ordinal);
        var integerDigits = (dot < 0 ? digits : digits[..dot]).TrimStart('0').Length;
        if (parsed.Scale > maxScale || integerDigits > maxIntegerDigits)
        {
            return false;
        }

        value = parsed;
        return true;
    }

    public static string Format(decimal value)
    {
        var text = value.ToString(CultureInfo.InvariantCulture);
        if (!text.Contains('.', StringComparison.Ordinal)) return text;
        text = text.TrimEnd('0').TrimEnd('.');
        return text is "" or "-0" ? "0" : text;
    }
}
