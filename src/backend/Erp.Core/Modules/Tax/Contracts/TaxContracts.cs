using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.Tax.Contracts;

public sealed record TaxCodeDto(Guid Id, string CountryCode, string Code, string Name, string TaxKind, string Rate,
    string PriceMode, string RoundingMode, bool Recoverable, string AccountRole, DateOnly EffectiveFrom, DateOnly? EffectiveTo,
    string LegalBasis, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record TaxLineResult(decimal NetAmount, decimal TaxAmount, decimal GrossAmount);

public static class TaxMath
{
    /// <summary>Tính VAT theo dòng (ALG-29): giá chưa thuế hoặc giá gồm thuế, dùng decimal & RoundingPolicy (H1-03).</summary>
    public static TaxLineResult ComputeLine(decimal amount, decimal rate, string priceMode, int scale, RoundingPolicy? policy = null)
    {
        if (rate is < 0m or > 1m) throw new ErpException(PlatformErrors.InvalidField("rate", "tax.rate.invalid", "Rate 0..1."));
        var rp = policy ?? RoundingPolicy.Default;
        if (priceMode == "inclusive")
        {
            var tax = rp.Round(RoundingPolicy.Divide(RoundingPolicy.Multiply(amount, rate, "amount"), 1m + rate, "rate"), scale);
            var net = amount - tax;
            return new TaxLineResult(net, tax, amount);
        }
        var taxEx = rp.Round(RoundingPolicy.Multiply(amount, rate, "amount"), scale);
        return new TaxLineResult(amount, taxEx, amount + taxEx);
    }

    /// <summary>Làm tròn thuế cấp chứng từ và phân bổ chênh lệch về các dòng bằng largest remainder (ALG-29).</summary>
    public static IReadOnlyList<TaxLineResult> ComputeDocumentExclusive(IReadOnlyList<decimal> netBases, decimal rate, int scale, RoundingPolicy? policy = null)
    {
        ArgumentNullException.ThrowIfNull(netBases);
        if (netBases.Count == 0) return [];
        var rp = policy ?? RoundingPolicy.Default;
        decimal step = 1m;
        for (var i = 0; i < scale; i++) step /= 10m;
        var totalBase = netBases.Sum();
        var totalTax = rp.Round(RoundingPolicy.Multiply(totalBase, rate, "totalBase"), scale);
        var exact = netBases.Select(b => RoundingPolicy.Multiply(b, rate, "base")).ToArray();
        var rounded = exact.Select(x => rp.Round(x, scale)).ToArray();
        var diff = totalTax - rounded.Sum();
        var units = (int)RoundingPolicy.Divide(Math.Abs(diff), step, "diff");
        var sign = diff >= 0m ? 1m : -1m;
        var order = Enumerable.Range(0, exact.Length)
            .OrderByDescending(i => sign > 0m ? exact[i] - rounded[i] : rounded[i] - exact[i])
            .ThenBy(i => i)
            .ToArray();
        for (var k = 0; k < units && k < order.Length; k++) rounded[order[k]] += sign * step;
        return netBases.Select((b, i) => new TaxLineResult(b, rounded[i], b + rounded[i])).ToList();
    }
}
