using Erp.BuildingBlocks.Errors;

namespace Erp.Core.Modules.Cutover.Contracts;

public sealed record CutoverBatchDto(Guid Id, Guid LedgerId, DateOnly CutoffDate, string SourceHash, long RevisionNo,
    string GlTotalDebit, string GlTotalCredit, Guid? GlJournalId, bool Reconciled, string Status,
    Guid PreparedBy, Guid? ApprovedBy, Guid? LockedBy, DateTimeOffset? LockedAt, string? UnlockReason, long Version);

public sealed record CutoverDetailItemDto(Guid Id, Guid BatchId, string SubledgerKind, string ControlAccountCode,
    string PartyOrItemRef, string Quantity, string Amount, string CurrencyCode, long Version);

public sealed record CutoverReconcileCheck(string ControlAccountCode, decimal GlControlAmount, decimal SubledgerDetailSum, decimal Difference, bool Matched);

public static class CutoverRules
{
    /// <summary>Q9 / PM-120 / PM-121 / VN-F03: GL opening cân tuyệt đối và mọi control account khớp tổng chi tiết phân hệ.</summary>
    public static IReadOnlyList<CutoverReconcileCheck> EvaluateReconciliation(
        IReadOnlyDictionary<string, decimal> glControlBalances,
        IReadOnlyList<(string ControlAccountCode, decimal Amount)> detailItems)
    {
        ArgumentNullException.ThrowIfNull(glControlBalances);
        ArgumentNullException.ThrowIfNull(detailItems);
        var grouped = detailItems.GroupBy(x => x.ControlAccountCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount), StringComparer.OrdinalIgnoreCase);
        var checks = new List<CutoverReconcileCheck>(glControlBalances.Count);
        foreach (var (code, glBal) in glControlBalances)
        {
            var detailSum = grouped.GetValueOrDefault(code, 0m);
            var diff = glBal - detailSum;
            checks.Add(new CutoverReconcileCheck(code, glBal, detailSum, diff, diff == 0m));
        }
        return checks;
    }

    public static void EnsureBalanced(decimal totalDebit, decimal totalCredit)
    {
        if (totalDebit <= 0m || totalDebit != totalCredit)
            throw new ErpException(new ErpError("int.cutover.gl_unbalanced", ErrorKind.Validation, "GL opening batch must balance (Dr == Cr > 0) without OB-CLR plug (Q9)."));
    }
}
