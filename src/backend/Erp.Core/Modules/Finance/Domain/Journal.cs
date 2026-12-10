using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Finance.Domain;

public enum JournalState
{
    Draft,
    Submitted,
    Approved,
    Posted,
    Rejected,
    Cancelled,
}

public enum JournalType
{
    Manual,
    Automatic,
    Reversal,
}

/// <summary>
/// Journal header + lines (FIN-03/04/06). State: draft → submitted → approved → posted; rejected/cancelled.
/// Chuyển sang posted chỉ qua posting engine + function DB (seal); posted bất biến, sửa sai bằng reversal (FIN-06).
/// Ledger và posting_date cố định sau khi tạo vì là partition/FK key của lines.
/// </summary>
public sealed class Journal : ICompanyScopedEntity
{
    private readonly List<JournalLine> _lines = [];

    private Journal()
    {
    }

    public Guid TenantId { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid Id { get; private set; }
    public Guid LedgerId { get; private set; }
    public Guid FiscalPeriodId { get; private set; }
    public DateOnly PostingDate { get; private set; }
    public JournalType JournalType { get; private set; }
    public JournalState State { get; private set; }
    public string? DocumentNumber { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public string? Reference { get; private set; }
    public string FunctionalCurrency { get; private set; } = string.Empty;
    public int FunctionalScale { get; private set; }
    public string PolicyVersion { get; private set; } = string.Empty;
    public Guid? ReversalOfJournalId { get; private set; }
    public string? Reason { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? SubmittedBy { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public Guid? ApprovedBy { get; private set; }
    public DateTimeOffset? ApprovedAt { get; private set; }
    public Guid? RejectedBy { get; private set; }
    public DateTimeOffset? RejectedAt { get; private set; }
    public Guid? PostedBy { get; private set; }
    public DateTimeOffset? PostedAt { get; private set; }
    public Guid? CancelledBy { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public long RowVersion { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<JournalLine> Lines => _lines;

    public decimal TotalDebit => _lines.Sum(l => l.Debit);

    public decimal TotalCredit => _lines.Sum(l => l.Credit);

    public static Journal Create(
        Guid id,
        ExecutionScope scope,
        Guid ledgerId,
        Guid fiscalPeriodId,
        DateOnly postingDate,
        JournalType type,
        Currency functionalCurrency,
        string description,
        string? reference,
        string policyVersion,
        IReadOnlyList<JournalLineData> lines,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(functionalCurrency);
        var actor = scope.User ?? throw new ErpException(PlatformErrors.ScopeMissing("user"));
        var journal = new Journal
        {
            TenantId = scope.RequiredTenant.Value,
            CompanyId = scope.RequiredCompany.Value,
            Id = id,
            LedgerId = ledgerId,
            FiscalPeriodId = fiscalPeriodId,
            PostingDate = postingDate,
            JournalType = type,
            State = type == JournalType.Automatic ? JournalState.Approved : JournalState.Draft,
            Description = description,
            Reference = reference,
            FunctionalCurrency = functionalCurrency.Code,
            FunctionalScale = functionalCurrency.MinorUnit,
            PolicyVersion = policyVersion,
            CreatedBy = actor.Value,
            CreatedAt = now,
            RowVersion = 1,
            UpdatedAt = now,
        };
        journal.SetLines(lines, now);
        return journal;
    }

    /// <summary>FIN-06: tạo bút toán đảo (cùng dòng, đổi chiều) ở trạng thái submitted; gốc posted giữ nguyên.</summary>
    public static Journal CreateReversal(Guid id, Journal original, ExecutionScope scope, Guid fiscalPeriodId, DateOnly postingDate, string reason, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (original.State != JournalState.Posted)
        {
            throw new ErpException(FinanceErrors.InvalidState(original.State.ToString(), "đảo"));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ErpException(FinanceErrors.ReasonRequired());
        }

        var reversal = Create(
            id,
            scope,
            original.LedgerId,
            fiscalPeriodId,
            postingDate,
            JournalType.Reversal,
            new Currency(original.FunctionalCurrency, original.FunctionalScale),
            $"Đảo {original.DocumentNumber}",
            original.DocumentNumber,
            original.PolicyVersion,
            original.Lines.OrderBy(l => l.LineNo).Select(l => l.ToReversedData()).ToList(),
            now);
        reversal.ReversalOfJournalId = original.Id;
        reversal.Reason = reason.Trim();
        reversal.Submit(scope.RequiredUser, now);
        return reversal;
    }

    public void UpdateDraft(string description, string? reference, IReadOnlyList<JournalLineData> lines, long expectedVersion, DateTimeOffset now)
    {
        EnsureVersion(expectedVersion);
        EnsureState("sửa", JournalState.Draft);
        Description = description;
        Reference = reference;
        SetLines(lines, now);
        Touch(now);
    }

    public void Submit(UserId actor, DateTimeOffset now)
    {
        EnsureState("gửi duyệt", JournalState.Draft);
        EnsureBalanced();
        SubmittedBy = actor.Value;
        SubmittedAt = now;
        State = JournalState.Submitted;
        Touch(now);
    }

    /// <summary>SOD-03: người lập/gửi ≠ người duyệt (N0 = 0, D1).</summary>
    public void Approve(UserId actor, DateTimeOffset now)
    {
        EnsureState("duyệt", JournalState.Submitted);
        SodPolicy.EnsureDistinctActor("SOD-03", actor, new UserId(CreatedBy), ToUser(SubmittedBy));
        EnsureBalanced();
        ApprovedBy = actor.Value;
        ApprovedAt = now;
        State = JournalState.Approved;
        Touch(now);
    }

    public void Reject(UserId actor, string reason, DateTimeOffset now)
    {
        EnsureState("từ chối", JournalState.Submitted);
        SodPolicy.EnsureDistinctActor("SOD-03", actor, new UserId(CreatedBy), ToUser(SubmittedBy));
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ErpException(FinanceErrors.ReasonRequired());
        }

        Reason = reason.Trim();
        RejectedBy = actor.Value;
        RejectedAt = now;
        State = JournalState.Rejected;
        Touch(now);
    }

    public void Cancel(UserId actor, string reason, DateTimeOffset now)
    {
        EnsureState("hủy", JournalState.Draft, JournalState.Submitted, JournalState.Approved, JournalState.Rejected);
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ErpException(FinanceErrors.ReasonRequired());
        }

        Reason = reason.Trim();
        CancelledBy = actor.Value;
        CancelledAt = now;
        State = JournalState.Cancelled;
        Touch(now);
    }

    /// <summary>SOD-04: người duyệt ≠ người post. Không đổi state ở đây: seal do DB function thực hiện.</summary>
    public void EnsureCanPost(UserId actor, long expectedVersion)
    {
        EnsureVersion(expectedVersion);
        EnsureState("ghi sổ", JournalState.Approved);
        if (JournalType != JournalType.Automatic)
        {
            SodPolicy.EnsureDistinctActor("SOD-04", actor, ToUser(ApprovedBy));
        }

        if (JournalType == JournalType.Reversal)
        {
            // FIN-06: người đề xuất đảo ≠ người post.
            SodPolicy.EnsureDistinctActor("FIN-06", actor, new UserId(CreatedBy));
        }

        EnsureBalanced();
    }

    public void EnsureVersion(long expectedVersion)
    {
        if (RowVersion != expectedVersion)
        {
            throw new ErpException(PlatformErrors.VersionMismatch());
        }
    }

    /// <summary>Kiểm cân bằng functional, mỗi dòng một phía dương, scale theo minor unit; đơn tiền tệ cân cả nguyên tệ.</summary>
    public void EnsureBalanced()
    {
        if (_lines.Count < 2)
        {
            throw new ErpException(FinanceErrors.LinesRequired());
        }

        foreach (var line in _lines)
        {
            if (line.Debit < 0m || line.Credit < 0m || (line.Debit > 0m) == (line.Credit > 0m))
            {
                throw new ErpException(FinanceErrors.LineOneSided(line.LineNo));
            }

            if (!RoundingPolicy.IsAtScale(line.Debit, FunctionalScale) || !RoundingPolicy.IsAtScale(line.Credit, FunctionalScale)
                || !RoundingPolicy.IsAtScale(line.TransactionDebit, line.TransactionScale) || !RoundingPolicy.IsAtScale(line.TransactionCredit, line.TransactionScale))
            {
                throw new ErpException(FinanceErrors.AmountScale(line.LineNo, FunctionalScale));
            }
        }

        if (TotalDebit != TotalCredit)
        {
            throw new ErpException(FinanceErrors.Unbalanced(TotalDebit, TotalCredit));
        }

        if (_lines.Select(l => l.TransactionCurrency).Distinct(StringComparer.Ordinal).Count() == 1
            && _lines.Sum(l => l.TransactionDebit) != _lines.Sum(l => l.TransactionCredit))
        {
            throw new ErpException(FinanceErrors.UnbalancedTransactionCurrency());
        }
    }

    /// <summary>Cập nhật tại chỗ theo line_no (PK chứa line_no) để EF không xóa/chèn cùng khóa.</summary>
    private void SetLines(IReadOnlyList<JournalLineData> lines, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count < 2)
        {
            throw new ErpException(FinanceErrors.LinesRequired());
        }

        var ordered = _lines.OrderBy(l => l.LineNo).ToList();
        for (var i = 0; i < lines.Count; i++)
        {
            if (i < ordered.Count)
            {
                ordered[i].Apply(lines[i]);
            }
            else
            {
                _lines.Add(new JournalLine(this, i + 1, lines[i], now));
            }
        }

        for (var i = ordered.Count - 1; i >= lines.Count; i--)
        {
            _lines.Remove(ordered[i]);
        }
    }

    private void EnsureState(string action, params JournalState[] allowed)
    {
        if (!allowed.Contains(State))
        {
            throw new ErpException(FinanceErrors.InvalidState(State.ToString(), action));
        }
    }

    private void Touch(DateTimeOffset now)
    {
        RowVersion++;
        UpdatedAt = now;
    }

    private static UserId? ToUser(Guid? id) => id is { } v ? new UserId(v) : null;
}
