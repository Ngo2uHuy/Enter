using System.Numerics;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.Purchasing.Contracts;

/// <summary>PUR-04/MDM-03: exact conversion; reject precision loss instead of rounding physical stock.</summary>
public static class ReceiptQuantityMath
{
    private const decimal StorageUnit = 100000000m;
    private static readonly BigInteger StorageLimit = BigInteger.Pow(10, 28);

    public static decimal Convert(decimal quantity, decimal factor, int quantityScale, int baseScale)
    {
        if (quantity <= 0m || factor <= 0m || quantityScale is < 0 or > 8 || baseScale is < 0 or > 8
            || !RoundingPolicy.IsAtScale(quantity, quantityScale) || !RoundingPolicy.IsAtScale(factor, 8))
            throw Invalid("Quantity must match the selected UOM precision.");
        var product = Units(quantity) * Units(factor);
        if (product % BigInteger.Pow(10, 16 - baseScale) != 0)
            throw Invalid("Converted quantity is not representable in the base UOM.");
        return Stored(product / new BigInteger(StorageUnit));
    }

    public static decimal Maximum(decimal ordered, decimal tolerance)
    {
        if (ordered <= 0m || tolerance is < 0m or > 1m || !RoundingPolicy.IsAtScale(tolerance, 6))
            throw Invalid("Invalid ordered quantity or tolerance.");
        // Existing PUR policy: half-up at storage scale 8, with an exact intermediate.
        var numerator = Units(ordered) * (1000000 + new BigInteger(tolerance * 1000000m));
        return Stored((numerator + 500000) / 1000000);
    }

    private static BigInteger Units(decimal value)
    {
        if (value < 0m || value >= 100000000000000000000m || !RoundingPolicy.IsAtScale(value, 8))
            throw Invalid("Quantity exceeds numeric(28,8).");
        return new BigInteger(value * StorageUnit);
    }

    private static decimal Stored(BigInteger units)
    {
        if (units <= 0 || units >= StorageLimit) throw Invalid("Converted quantity exceeds numeric(28,8).");
        return (decimal)units / StorageUnit;
    }

    private static ErpException Invalid(string message) => new(PlatformErrors.InvalidField("quantity", "pur.input.invalid", message));
}
