using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.Assets.Contracts;

public sealed record DepreciationPolicyDto(Guid Id, string Code, string Name, string Method, int UsefulLifeMonths,
    string ResidualRate, DateOnly EffectiveFrom, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record FixedAssetDto(Guid Id, Guid LedgerId, string AssetCode, string Name, string AssetGroup,
    Guid PolicyId, Guid? SourceInvoiceId, Guid? CustodianUserId, string? LocationName, DateOnly CapitalizationDate,
    string OriginalCost, string ResidualValue, string AccumulatedDepreciation, int UsefulLifeMonths,
    string CurrencyCode, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record DepreciationRunDto(Guid Id, Guid AssetId, Guid FiscalPeriodId, string PeriodKey,
    string DepreciationAmount, string Status, Guid? JournalId, long Version);

public sealed record AssetDisposalDto(Guid Id, Guid AssetId, DateOnly DisposalDate, string DisposalKind,
    string ProceedsAmount, string DisposalCost, string NbvAtDisposal, string GainLoss, bool RelatedParty,
    string Status, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record PrepaidToolItemDto(Guid Id, Guid LedgerId, string Code, string Name, string ItemKind,
    Guid? CustodianUserId, string? LocationName, DateOnly StartDate, string TotalAmount, string AllocatedAmount,
    int TotalPeriods, int AllocatedPeriods, string CurrencyCode, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public static class AssetMath
{
    /// <summary>ALG-30 (AST-03/04): khấu hao đường thẳng hoặc số dư giảm dần có điều chỉnh (chuyển sang đường thẳng khi SL ≥ DB); lũy kế không vượt (cost - residual).</summary>
    public static decimal ComputePeriodDepreciation(decimal originalCost, decimal residualValue, decimal accumulated, int usefulLifeMonths, string method, int scale, int? activeDays = null, int? daysInPeriod = null, int? remainingMonths = null)
    {
        var depreciable = originalCost - residualValue;
        var remaining = depreciable - accumulated;
        if (remaining <= 0m) return 0m;
        var rp = RoundingPolicy.Default;
        var straightLine = RoundingPolicy.Divide(depreciable, usefulLifeMonths, "usefulLifeMonths");
        decimal baseAmt;
        if (method == "declining_balance")
        {
            var factor = usefulLifeMonths <= 48 ? 1.5m : usefulLifeMonths <= 72 ? 2.0m : 2.5m;
            var declining = RoundingPolicy.Divide(RoundingPolicy.Multiply(originalCost - accumulated, factor, "nbv"), usefulLifeMonths, "usefulLifeMonths");
            var remSl = remainingMonths is > 0 ? RoundingPolicy.Divide(remaining, remainingMonths.Value, "remainingMonths") : straightLine;
            baseAmt = remSl >= declining ? remSl : declining;
        }
        else
        {
            baseAmt = straightLine;
        }
        if (activeDays is { } ad && daysInPeriod is { } dp && dp > 0 && ad < dp)
            baseAmt = RoundingPolicy.Divide(RoundingPolicy.Multiply(baseAmt, ad, "activeDays"), dp, "daysInPeriod");
        var rounded = rp.Round(baseAmt, scale);
        return rounded >= remaining ? remaining : rounded;
    }

    /// <summary>AST-09 (F6 / PM-076 / ALG-30): phân bổ CCDC/242 đường thẳng; kỳ cuối nhận chính xác phần còn lại để số dư 242 = 0.</summary>
    public static decimal ComputePrepaidAllocation(decimal totalAmount, decimal allocatedAmount, int totalPeriods, int allocatedPeriods, int scale)
    {
        var remaining = totalAmount - allocatedAmount;
        if (remaining <= 0m || allocatedPeriods >= totalPeriods) return 0m;
        if (allocatedPeriods + 1 >= totalPeriods) return remaining;
        return RoundingPolicy.Default.Round(RoundingPolicy.Divide(totalAmount, totalPeriods, "totalPeriods"), scale);
    }

    /// <summary>AST-06 (PM-071..073): tính NBV và lãi/lỗ thanh lý tài sản cố định.</summary>
    public static (decimal Nbv, decimal GainLoss) ComputeDisposal(decimal originalCost, decimal accumulatedDepreciation, decimal proceeds, decimal disposalCost)
    {
        if (accumulatedDepreciation > originalCost) throw new ErpException(PlatformErrors.InvalidField("accumulatedDepreciation", "ast.invalid_acc", "Accumulated exceeds cost."));
        var nbv = originalCost - accumulatedDepreciation;
        return (nbv, proceeds - nbv - disposalCost);
    }
}
