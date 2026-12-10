using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;

namespace Erp.Core.Platform.Authorization;

public enum SodLevel
{
    /// <summary>Chặn cứng (CC).</summary>
    Block,

    /// <summary>Cảnh báo + ngoại lệ có chủ rủi ro (CB, GRC-02 lát S1).</summary>
    Warn,
}

/// <summary>Cặp quyền xung đột kiểm lúc cấp quyền (grant-time, PERMISSION-MATRIX §5).</summary>
public sealed record SodRule(string RuleId, PermissionKey First, PermissionKey Second, SodLevel Level);

public sealed record SodConflict(SodRule Rule, string Message);

/// <summary>Hook SoD: grant-time (IAM-03 gán role) và transaction-time (maker ≠ checker trên cùng chứng từ).</summary>
public static class SodPolicy
{
    /// <summary>Grant-time: trả các rule bị vi phạm nếu tập quyền sau khi gán chứa cả hai vế.</summary>
    public static IReadOnlyList<SodConflict> EvaluateGrant(IEnumerable<SodRule> rules, IReadOnlySet<string> effectiveAfterGrant)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(effectiveAfterGrant);
        return rules
            .Where(r => effectiveAfterGrant.Contains(r.First.Value) && effectiveAfterGrant.Contains(r.Second.Value))
            .Select(r => new SodConflict(r, $"{r.RuleId}: {r.First} xung đột {r.Second}"))
            .ToList();
    }

    /// <summary>Transaction-time: actor bước hiện tại không được trùng actor của các bước trước (SOD-03/04). N0 = 0 (D1).</summary>
    public static void EnsureDistinctActor(string ruleId, UserId actor, params UserId?[] previousActors)
    {
        ArgumentNullException.ThrowIfNull(previousActors);
        if (previousActors.Any(p => p is { } prev && prev == actor))
        {
            throw new ErpException(new ErpError(
                "iam.sod.same_actor",
                ErrorKind.Forbidden,
                $"{ruleId}: cùng người không được thực hiện hai bước xung đột trên cùng chứng từ."));
        }
    }
}
