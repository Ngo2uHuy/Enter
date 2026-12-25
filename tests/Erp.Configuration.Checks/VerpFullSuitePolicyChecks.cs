using Erp.BuildingBlocks.Errors;
using Erp.Core.Modules.VerpWave1Hrm.Application;
using Erp.Core.Modules.VerpWave2Inventory.Application;
using Erp.Core.Modules.VerpWave2Inventory.Contracts;
using Erp.Core.Modules.VerpExtendedSuite.Application;
using Erp.Core.Modules.VerpExtendedSuite.Contracts;

namespace Erp.Core.Modules.VerpWave1Hrm.Contracts
{
    internal static class VerpWave1HrmPolicyChecks
    {
        public static void Run()
        {
            if (VerpHrmLeaveMath.ComputeAnnualEntitlement(12m, 11, 5, 1m) != 14m)
                throw new InvalidOperationException("Seniority leave entitlement calculation failed.");
            if (VerpHrmLeaveMath.ComputeLeaveDays(new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26), "full") != 3m)
                throw new InvalidOperationException("Full-day leave calculation failed.");
            if (VerpHrmLeaveMath.ComputeLeaveDays(new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 24), "am") != 0.5m)
                throw new InvalidOperationException("Half-day leave calculation failed.");
            if (VerpHrmLeaveMath.ComputeWeightedOvertimeHours(2.5m, 1.5m) != 3.75m)
                throw new InvalidOperationException("Weighted OT calculation failed.");
            if (!VerpHrmLeaveMath.IsMissingPunch("08:00", null, null) || VerpHrmLeaveMath.IsMissingPunch(null, null, "P"))
                throw new InvalidOperationException("Missing punch detection failed.");
        }
    }
}

namespace Erp.Core.Modules.VerpWave2Inventory.Contracts
{
    internal static class VerpWave2InventoryPolicyChecks
    {
        public static void Run()
        {
            var boms = new Dictionary<string, ProductBomDto>(StringComparer.OrdinalIgnoreCase)
            {
                ["FG-1"] = new(Guid.NewGuid(), "BOM-1", "FG-1", 1, "1", true, [new("SEMI-1", "2", "10")], 1),
                ["SEMI-1"] = new(Guid.NewGuid(), "BOM-2", "SEMI-1", 1, "1", true, [new("RM-1", "3", "0")], 1),
            };
            var exploded = VerpBomMath.ExplodeFlat("FG-1", 10m, boms);
            if (exploded.Count != 1 || exploded[0].ComponentItemCode != "RM-1" || exploded[0].NetRequiredQty != "66")
                throw new InvalidOperationException("Multi-level BOM explosion failed.");

            var cyclic = new Dictionary<string, ProductBomDto>(StringComparer.OrdinalIgnoreCase)
            {
                ["A"] = new(Guid.NewGuid(), "B1", "A", 1, "1", true, [new("B", "1", "0")], 1),
                ["B"] = new(Guid.NewGuid(), "B2", "B", 1, "1", true, [new("A", "1", "0")], 1),
            };
            var caughtCycle = false;
            try { _ = VerpBomMath.ExplodeFlat("A", 1m, cyclic); } catch (ErpException ex) when (ex.Error.Code == "inv.bom.cycle_detected") { caughtCycle = true; }
            if (!caughtCycle) throw new InvalidOperationException("BOM cycle detection failed.");
        }
    }
}

namespace Erp.Core.Modules.VerpExtendedSuite.Contracts
{
    internal static class VerpExtendedSuitePolicyChecks
    {
        public static void Run()
        {
            if (VerpExtendedMath.ComputeTierNetPrice(100000m, 5m) != 95000m)
                throw new InvalidOperationException("Tier net price calculation failed.");
            if (VerpExtendedMath.ComputeOrderNetProfit(250_000_000m, 165_000_000m, 15_000_000m) != 70_000_000m)
                throw new InvalidOperationException("Order P&L calculation failed.");
            var aqlRules = new List<AqlRuleDto> { new(Guid.NewGuid(), "AQL-II-G", 151, 280, "II", "1.0", 32, 1, 2) };
            var matched = VerpExtendedMath.MatchAqlRule(200, "II", aqlRules);
            if (matched is null || matched.SampleSize != 32)
                throw new InvalidOperationException("AQL lookup failed.");
            if (VerpExtendedMath.ComputeSnapshotChecksum("TB", "2026-12", "{}").Length != 64)
                throw new InvalidOperationException("Snapshot SHA256 failed.");
        }
    }
}
