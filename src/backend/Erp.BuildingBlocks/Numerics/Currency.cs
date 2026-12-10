using Erp.BuildingBlocks.Errors;

namespace Erp.BuildingBlocks.Numerics;

/// <summary>
/// Loại tiền + minor unit (số chữ số thập phân hợp lệ của số tiền đã ghi sổ). Minor unit lấy từ master currency
/// (MDM-04 / bảng platform.currency), không hardcode trong module.
/// </summary>
public sealed record Currency
{
    /// <summary>Storage tiền là numeric(28,8) (BLUEPRINT §3) nên minor unit không vượt 8.</summary>
    public const int MaxMinorUnit = 8;

    public Currency(string code, int minorUnit)
    {
        if (code is null || code.Length != 3 || !code.All(char.IsAsciiLetterUpper))
        {
            throw new ErpException(PlatformErrors.InvalidField("currency", "platform.currency.invalid_code", "Mã tiền tệ phải là 3 chữ cái in hoa (ISO 4217)."));
        }

        if (minorUnit is < 0 or > MaxMinorUnit)
        {
            throw new ErpException(PlatformErrors.InvalidField("currency", "platform.currency.invalid_minor_unit", "Minor unit ngoài miền 0..8."));
        }

        Code = code;
        MinorUnit = minorUnit;
    }

    public string Code { get; }
    public int MinorUnit { get; }

    public override string ToString() => Code;
}
