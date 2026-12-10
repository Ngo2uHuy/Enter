using Erp.BuildingBlocks.Errors;

namespace Erp.BuildingBlocks.Numerics;

/// <summary>Số tiền decimal kèm loại tiền. Không bao giờ dùng double/float (H1-03).</summary>
public readonly record struct Money(decimal Amount, Currency Currency)
{
    public static Money Zero(Currency currency) => new(0m, currency);

    public bool IsZero => Amount == 0m;

    public bool IsRoundedToMinorUnit => RoundingPolicy.IsAtScale(Amount, Currency.MinorUnit);

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Checked(Amount, other.Amount, negateRight: false), Currency);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Checked(Amount, other.Amount, negateRight: true), Currency);
    }

    public Money Negate() => new(-Amount, Currency);

    public Money Round(RoundingPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        return new Money(policy.RoundToMinorUnit(Amount, Currency), Currency);
    }

    public static Money operator +(Money left, Money right) => left.Add(right);

    public static Money operator -(Money left, Money right) => left.Subtract(right);

    public override string ToString() => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Amount} {Currency.Code}");

    private void EnsureSameCurrency(Money other)
    {
        if (!string.Equals(Currency.Code, other.Currency.Code, StringComparison.Ordinal))
        {
            throw new ErpException(PlatformErrors.CurrencyMismatch());
        }
    }

    private static decimal Checked(decimal left, decimal right, bool negateRight)
    {
        try
        {
            return negateRight ? left - right : left + right;
        }
        catch (OverflowException ex)
        {
            throw new ErpException(PlatformErrors.NumericOverflow("amount"), ex);
        }
    }
}
