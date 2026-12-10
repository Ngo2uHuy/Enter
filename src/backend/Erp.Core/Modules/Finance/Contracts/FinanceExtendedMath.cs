using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.Finance.Contracts;

public sealed record FxMonetaryItem(string AccountCode, bool IsAsset, decimal ForeignBalance, decimal CarryingFunctionalAmount);
public sealed record FxRevalItemResult(string AccountCode, decimal ClosingRateUsed, decimal RevaluedAmount, decimal GainLossDelta);
public sealed record Closing911Result(decimal NetRevenue, decimal TotalIncome, decimal TotalExpense, decimal NetProfitLoss, decimal Ending911Balance);
public sealed record VndTranslationResult(decimal AssetsVnd, decimal LiabilitiesVnd, decimal EquityHistoricalVnd, decimal NetProfitVnd, decimal TranslationEquityDiff);

public static class FinanceExtendedMath
{
    /// <summary>Kiểm tra giới hạn dòng làm tròn theo Q8/PM-124: min(100 minor units, ceil(components/2) minor units).</summary>
    public static void ValidateRoundingBound(decimal delta, int roundedComponentCount, int minorUnit)
    {
        if (roundedComponentCount <= 0) throw new ErpException(PlatformErrors.InvalidField("roundedComponentCount", "fin.rounding.invalid", "> 0."));
        decimal step = 1m;
        for (var i = 0; i < minorUnit; i++) step /= 10m;
        var halfUpComponents = (roundedComponentCount + 1) / 2;
        var maxUnits = Math.Min(100, halfUpComponents);
        var maxDelta = RoundingPolicy.Multiply(maxUnits, step, "roundingBound");
        if (Math.Abs(delta) > maxDelta)
            throw new ErpException(new ErpError("fin.rounding.bound_exceeded", ErrorKind.Validation, $"Rounding delta {delta} exceeds bound {maxDelta} (Q8)."));
    }

    /// <summary>Đánh giá lại khoản mục tiền tệ ngoại tệ cuối kỳ (FIN-09, Q3/Q4, PM-112..114): buy cho tài sản, sell cho nợ phải trả.</summary>
    public static (IReadOnlyList<FxRevalItemResult> Items, decimal NetGainLoss) ComputeFxRevaluation(
        IReadOnlyList<FxMonetaryItem> items, decimal closingBuyRate, decimal closingSellRate, int functionalScale)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (closingBuyRate <= 0m || closingSellRate <= 0m) throw new ErpException(PlatformErrors.InvalidField("rate", "fin.fx.invalid_rate", "Rate > 0."));
        var results = new List<FxRevalItemResult>(items.Count);
        decimal net = 0m;
        foreach (var item in items)
        {
            var rate = item.IsAsset ? closingBuyRate : closingSellRate;
            var revalued = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(item.ForeignBalance, rate, "foreignBalance"), functionalScale);
            // Tài sản tăng = lãi (+), nợ phải trả tăng = lỗ (-)
            var delta = item.IsAsset ? revalued - item.CarryingFunctionalAmount : item.CarryingFunctionalAmount - revalued;
            net += delta;
            results.Add(new FxRevalItemResult(item.AccountCode, rate, revalued, delta));
        }
        return (results, net);
    }

    /// <summary>Kết chuyển 911 cuối kỳ (FIN-18, PM-115..118): bảo đảm số dư 911 = 0 sau kết chuyển sang 4212.</summary>
    public static Closing911Result ComputeClosing911(decimal grossRevenue511, decimal reductions521, decimal financeIncome515, decimal otherIncome711,
        decimal cogs632, decimal financeExp635, decimal sellingExp641, decimal adminExp642, decimal otherExp811, decimal citExp821)
    {
        var netRev = grossRevenue511 - reductions521;
        var totalInc = netRev + financeIncome515 + otherIncome711;
        var totalExp = cogs632 + financeExp635 + sellingExp641 + adminExp642 + otherExp811 + citExp821;
        var profit = totalInc - totalExp;
        return new Closing911Result(netRev, totalInc, totalExp, profit, 0m);
    }

    /// <summary>Quy đổi BCTC sang VND (FIN-20, PM-122, ALG-15): KHÔNG tạo journal; chênh lệch trình bày trong vốn chủ sở hữu.</summary>
    public static VndTranslationResult TranslateFinancialsToVnd(decimal assets, decimal liabilities, decimal equityHistorical, decimal netProfit,
        decimal closingRate, decimal averageRate, decimal historicalRate)
    {
        if (closingRate <= 0m || averageRate <= 0m || historicalRate <= 0m) throw new ErpException(PlatformErrors.InvalidField("rate", "fin.translation.invalid_rate", "Rates > 0."));
        var aVnd = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(assets, closingRate, "assets"), 0);
        var lVnd = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(liabilities, closingRate, "liabilities"), 0);
        var eVnd = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(equityHistorical, historicalRate, "equity"), 0);
        var pVnd = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(netProfit, averageRate, "netProfit"), 0);
        var diff = aVnd - lVnd - eVnd - pVnd;
        return new VndTranslationResult(aVnd, lVnd, eVnd, pVnd, diff);
    }
}
