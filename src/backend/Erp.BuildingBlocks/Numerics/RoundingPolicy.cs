using Erp.BuildingBlocks.Errors;

namespace Erp.BuildingBlocks.Numerics;

/// <summary>
/// Helper làm tròn chuẩn duy nhất (H1-03): mặc định AwayFromZero (half-up) cho tiền theo BLUEPRINT §3;
/// country pack có thể override bằng policy version khác. Analyzer ERP0002 chặn Math.Round/decimal.Round ngoài type này.
/// </summary>
public sealed record RoundingPolicy(string Code, int Version, MidpointRounding Mode)
{
    public static RoundingPolicy Default { get; } = new("money.half_up", 1, MidpointRounding.AwayFromZero);

    public decimal RoundToMinorUnit(decimal value, Currency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        return Round(value, currency.MinorUnit);
    }

    public decimal Round(decimal value, int scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(scale);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(scale, 28);
        return decimal.Round(value, scale, Mode);
    }

    /// <summary>Đúng khi giá trị không có phần lẻ dưới <paramref name="scale"/> (kiểm posted amount theo minor unit).</summary>
    public static bool IsAtScale(decimal value, int scale) => decimal.Round(value, scale, MidpointRounding.ToZero) == value;

    /// <summary>Nhân decimal có kiểm tra overflow, trả lỗi domain thay vì exception runtime.</summary>
    public static decimal Multiply(decimal left, decimal right, string field)
    {
        try
        {
            return left * right;
        }
        catch (OverflowException ex)
        {
            throw new ErpException(PlatformErrors.NumericOverflow(field), ex);
        }
    }

    public static decimal Divide(decimal left, decimal right, string field)
    {
        try
        {
            return left / right;
        }
        catch (OverflowException ex)
        {
            throw new ErpException(PlatformErrors.NumericOverflow(field), ex);
        }
    }
}
