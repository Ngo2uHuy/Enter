using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Modules.Sales.Contracts;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Configuration.Checks;

/// <summary>
/// Golden financial fixtures VN-F01..07 (ERP-COUNTRY-PACK-VN) và VERIFICATION §4.1 (A–F).
/// Dữ liệu synthetic 100%, chỉ compile trong giai đoạn coding (SEQ-01), thực thi tại WP-10.
/// </summary>
[Capability("FIN-04")]
[Capability("FIN-17")]
[Capability("INV-06")]
[Capability("SAL-06")]
[Capability("AP-10")]
internal static class GoldenFinancialFixtureChecks
{
    public static Task RunAsync()
    {
        // VERIFICATION §4.1 (A–F): 100@60 -> AP 6,600 (VAT 600) -> sell 40@100 + VAT 10% (4,400) -> receipt 2,200 -> return 10 -> cutoff tie-out
        var (avgAfterReceipt, stockVal) = InventoryCostingMath.ComputeMovingAverageReceipt(0m, 0m, 100m, 6_000m, 0);
        Assert(avgAfterReceipt == 60m && stockVal == 6_000m, "§4.1-A receipt stock=6,000.");
        var (cogs40, remStock60) = InventoryCostingMath.ComputeWeightedAverageIssue(100m, stockVal, 40m, 0);
        Assert(cogs40 == 2_400m && remStock60 == 3_600m, "§4.1-C COGS=2,400, rem=3,600.");
        var (salesNet, outVat, ar40) = SalesMath.ComputeLineTotals(40m, 100m, 0m, 0m, 0.10m, 0);
        Assert(salesNet == 4_000m && outVat == 400m && ar40 == 4_400m, "§4.1-C AR=4,400.");
        var arAfterReceipt = ar40 - 2_200m;
        var (retNet, retVat, retTotal) = SalesMath.ComputeLineTotals(10m, 100m, 0m, 0m, 0.10m, 0);
        var (_, finalStockVal) = InventoryCostingMath.ComputeMovingAverageReceipt(60m, remStock60, 10m, 600m, 0);
        Assert(finalStockVal == 4_200m && arAfterReceipt - retTotal == 1_100m && salesNet - retNet == 3_000m && cogs40 - 600m == 1_800m && outVat - retVat == 300m, "§4.1-F cutoff tie-out exact.");

        // VN-F01 + VN-F02: buy 10@100 + 10% VAT, sell 4@200 + 10% VAT, collect 440, return 1
        var (_, f01Stock) = InventoryCostingMath.ComputeMovingAverageReceipt(0m, 0m, 10m, 1_000m, 0);
        var (f02Cogs, f02Stock6) = InventoryCostingMath.ComputeWeightedAverageIssue(10m, f01Stock, 4m, 0);
        var (f02Rev, f02Vat, f02Ar) = SalesMath.ComputeLineTotals(4m, 200m, 0m, 0m, 0.10m, 0);
        var (f02RetRev, f02RetVat, f02RetAr) = SalesMath.ComputeLineTotals(1m, 200m, 0m, 0m, 0.10m, 0);
        var (_, f02FinalStock) = InventoryCostingMath.ComputeMovingAverageReceipt(6m, f02Stock6, 1m, 100m, 0);
        Assert(f02FinalStock == 700m && f02Ar - 440m - f02RetAr == 220m && f02Rev - f02RetRev == 600m && f02Cogs - 100m == 300m && f02Vat - f02RetVat == 60m, "VN-F01/02 tie-out exact.");

        // VN-F04: FX line rounding delta within Q8 bound -> 1 VND rounding_loss line
        var drAr = RoundingPolicy.Default.Round(1.00m * 1.005m, 0);
        var crRevA = RoundingPolicy.Default.Round(0.50m * 1.005m, 0);
        var crRevB = RoundingPolicy.Default.Round(0.50m * 1.005m, 0);
        var roundingLoss = (crRevA + crRevB) - drAr;
        Assert(drAr == 1m && crRevA == 1m && crRevB == 1m && roundingLoss == 1m, "VN-F04 functional balance with 1 VND rounding_loss.");

        // VN-F07: non-recoverable input tax capitalized into inventory (1000 + 100 = 1100), issue 4/10 -> COGS 440, stock 660
        var (f07Cogs, f07Rem) = InventoryCostingMath.ComputeWeightedAverageIssue(10m, 1_100m, 4m, 0);
        Assert(f07Cogs == 440m && f07Rem == 660m, "VN-F07 non-recoverable VAT inventory valuation exact.");

        return Task.CompletedTask;
    }
}
