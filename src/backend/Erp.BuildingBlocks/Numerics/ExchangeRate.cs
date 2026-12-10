using Erp.BuildingBlocks.Errors;

namespace Erp.BuildingBlocks.Numerics;

/// <summary>Hướng niêm yết tỷ giá; lưu kèm rate để không hiểu ngược (BLUEPRINT §3).</summary>
public enum RateQuoteBasis
{
    /// <summary>1 đơn vị From = Rate đơn vị To (vd 1 USD = 25 000 VND).</summary>
    PerUnitOfFrom,

    /// <summary>1 đơn vị To = Rate đơn vị From.</summary>
    PerUnitOfTo,
}

/// <summary>Snapshot tỷ giá numeric(28,12) kèm loại/ngày/nguồn; không tự fetch hay suy tỷ giá (Q3).</summary>
public sealed record ExchangeRate
{
    public const int MaxScale = 12;

    public ExchangeRate(Currency from, Currency to, decimal rate, RateQuoteBasis quoteBasis, string rateType, DateOnly rateDate, string source)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (rate <= 0m || rate.Scale > MaxScale)
        {
            throw new ErpException(PlatformErrors.InvalidField("exchangeRate", "platform.fx.invalid_rate", "Tỷ giá phải > 0 và tối đa 12 chữ số thập phân."));
        }

        From = from;
        To = to;
        Rate = rate;
        QuoteBasis = quoteBasis;
        RateType = rateType;
        RateDate = rateDate;
        Source = source;
    }

    public Currency From { get; }
    public Currency To { get; }
    public decimal Rate { get; }
    public RateQuoteBasis QuoteBasis { get; }
    public string RateType { get; }
    public DateOnly RateDate { get; }
    public string Source { get; }

    public static ExchangeRate Identity(Currency currency, DateOnly date)
        => new(currency, currency, 1m, RateQuoteBasis.PerUnitOfFrom, "identity", date, "identity");

    /// <summary>Quy đổi chưa làm tròn; caller làm tròn đúng bước policy quy định.</summary>
    public decimal ConvertUnrounded(decimal amountInFrom)
        => QuoteBasis == RateQuoteBasis.PerUnitOfFrom
            ? RoundingPolicy.Multiply(amountInFrom, Rate, "amount")
            : RoundingPolicy.Divide(amountInFrom, Rate, "amount");
}
