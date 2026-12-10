using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.Inventory.Contracts;

/// <summary>Thuật toán giá vốn ALG-03/04, Q2, F4 (POSTING-MATRIX): FIFO, bình quân di động, bình quân cuối kỳ, đích danh và recost-forward.</summary>
public static class InventoryCostingMath
{
    public static (decimal NewAvgCost, decimal NewTotalValue) ComputeMovingAverageReceipt(decimal currentQty, decimal currentValue, decimal receiptQty, decimal receiptValue, int minorScale)
    {
        if (receiptQty <= 0m || receiptValue < 0m) throw new ErpException(PlatformErrors.InvalidField("quantity", "inv.costing.invalid", "Receipt quantity must be positive."));
        var totalQty = currentQty + receiptQty;
        var totalVal = currentValue + receiptValue;
        var avg = totalQty <= 0m ? 0m : RoundingPolicy.Default.Round(totalVal / totalQty, minorScale + 4);
        return (avg, RoundingPolicy.Default.Round(totalVal, minorScale));
    }

    /// <summary>F4 (POSTING-MATRIX): xuất bình quân giữ phần tồn còn lại = tổng giá trị - giá xuất để không sinh sai số làm tròn.</summary>
    public static (decimal IssueCost, decimal RemainingValue) ComputeWeightedAverageIssue(decimal availableQty, decimal availableValue, decimal issueQty, int minorScale)
    {
        if (issueQty <= 0m || availableQty < issueQty) throw new ErpException(new ErpError("inv.stock.insufficient", ErrorKind.Conflict, "Insufficient available stock (Q2 negative stock disallowed)."));
        if (issueQty == availableQty) return (availableValue, 0m);
        var raw = (availableValue * issueQty) / availableQty;
        var issueCost = RoundingPolicy.Default.Round(raw, minorScale);
        if (issueCost > availableValue) issueCost = availableValue;
        return (issueCost, availableValue - issueCost);
    }

    /// <summary>ALG-03: tiêu hao lớp FIFO theo thứ tự (posting_date, seq); lớp cuối cùng hết lấy trọn remaining_value.</summary>
    public static (IReadOnlyList<FifoConsumption> Consumptions, decimal TotalIssueCost) ConsumeFifoLayers(IReadOnlyList<FifoLayerInput> orderedLayers, decimal issueQty, int minorScale)
    {
        if (issueQty <= 0m) throw new ErpException(PlatformErrors.InvalidField("quantity", "inv.costing.invalid", "Issue quantity must be positive."));
        var remaining = issueQty;
        var result = new List<FifoConsumption>();
        var totalCost = 0m;
        foreach (var layer in orderedLayers)
        {
            if (remaining <= 0m) break;
            if (layer.RemainingQty <= 0m) continue;
            var take = Math.Min(remaining, layer.RemainingQty);
            var val = take == layer.RemainingQty
                ? layer.RemainingValue
                : RoundingPolicy.Default.Round(RoundingPolicy.Multiply(take, layer.UnitCost, "quantity"), minorScale);
            if (val > layer.RemainingValue) val = layer.RemainingValue;
            result.Add(new(layer.LayerId, take, val));
            totalCost += val;
            remaining -= take;
        }
        if (remaining > 0m) throw new ErpException(new ErpError("inv.stock.insufficient", ErrorKind.Conflict, "Insufficient FIFO cost layers (Q2 negative stock disallowed)."));
        return (result, totalCost);
    }

    /// <summary>PM-047 / ALG-03: tính chênh lệch recost forward giữa giá vốn tính lại và giá vốn đã ghi sổ trong kỳ mở.</summary>
    public static decimal ComputeRecostDelta(decimal recomputedIssueCost, decimal previouslyPostedIssueCost, int minorScale)
        => RoundingPolicy.Default.Round(recomputedIssueCost - previouslyPostedIssueCost, minorScale);
}
