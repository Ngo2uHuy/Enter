using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Finance.Application;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;

namespace Erp.Api.Modules.Finance;

// DTO HTTP của Finance: số tiền/tỷ giá là string thập phân invariant (không qua JSON number/double, BLUEPRINT §5).

public sealed record JournalLineRequest(
    Guid AccountId,
    IReadOnlyList<Guid>? DimensionValueIds,
    string? Debit,
    string? Credit,
    string? Description,
    string? TransactionCurrency,
    string? TransactionDebit,
    string? TransactionCredit,
    string? ExchangeRate,
    string? RateQuoteBasis,
    string? RateType,
    DateOnly? RateDate);

public sealed record CreateJournalRequest(Guid LedgerId, DateOnly PostingDate, string Description, string? Reference, string PolicyVersion, IReadOnlyList<JournalLineRequest> Lines);

public sealed record UpdateJournalRequest(string Description, string? Reference, IReadOnlyList<JournalLineRequest> Lines);

public sealed record ReasonRequest(string Reason);

public sealed record ReverseJournalRequest(DateOnly? PostingDate, string Reason);

public sealed record JournalCommandResponse(Guid JournalId, long Version, string State, string? DocumentNumber)
{
    public static JournalCommandResponse From(JournalCommandResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new(result.JournalId, result.Version, result.State, result.DocumentNumber);
    }
}

public sealed record JournalLineResponse(
    long LineNo,
    Guid AccountId,
    string AccountCode,
    Guid? DimensionSetId,
    string? Description,
    string Debit,
    string Credit,
    string TransactionCurrency,
    string TransactionDebit,
    string TransactionCredit,
    string ExchangeRate,
    string RateQuoteBasis,
    string? RateType,
    DateOnly? RateDate);

public sealed record JournalResponse(
    Guid Id,
    Guid LedgerId,
    DateOnly PostingDate,
    string JournalType,
    string State,
    string? DocumentNumber,
    string Description,
    string? Reference,
    string Currency,
    Guid? ReversalOfJournalId,
    string? Reason,
    string TotalDebit,
    string TotalCredit,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    Guid? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    Guid? PostedBy,
    DateTimeOffset? PostedAt,
    long Version,
    IReadOnlyList<JournalLineResponse> Lines,
    IReadOnlyList<JournalSourceView>? Sources = null)
{
    public static JournalResponse From(JournalView v)
    {
        ArgumentNullException.ThrowIfNull(v);
        return new(
            v.Id, v.LedgerId, v.PostingDate, v.JournalType, v.State, v.DocumentNumber, v.Description, v.Reference, v.FunctionalCurrency,
            v.ReversalOfJournalId, v.Reason, DecimalText.Format(v.TotalDebit), DecimalText.Format(v.TotalCredit), v.CreatedBy, v.CreatedAt,
            v.ApprovedBy, v.ApprovedAt, v.PostedBy, v.PostedAt, v.Version,
            v.Lines.Select(l => new JournalLineResponse(
                l.LineNo, l.AccountId, l.AccountCode, l.DimensionSetId, l.Description, DecimalText.Format(l.Debit), DecimalText.Format(l.Credit),
                l.TransactionCurrency, DecimalText.Format(l.TransactionDebit), DecimalText.Format(l.TransactionCredit), DecimalText.Format(l.ExchangeRate),
                l.RateQuoteBasis, l.RateType, l.RateDate)).ToList(), v.Sources ?? []);
    }
}

public sealed record JournalSummaryResponse(Guid Id, DateOnly PostingDate, string JournalType, string State, string? DocumentNumber, string Description, string TotalDebit, long Version, DateTimeOffset CreatedAt);

public sealed record PageResponse<T>(IReadOnlyList<T> Items, string? NextCursor);

public sealed record TrialBalanceRowResponse(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    string OpeningDebit,
    string OpeningCredit,
    string PeriodDebit,
    string PeriodCredit,
    string ClosingDebit,
    string ClosingCredit);

public sealed record TrialBalanceTotalsResponse(string OpeningDebit, string OpeningCredit, string PeriodDebit, string PeriodCredit, string ClosingDebit, string ClosingCredit);

public sealed record TrialBalanceResponse(
    Guid LedgerId,
    DateOnly FromDate,
    DateOnly ToDate,
    string Currency,
    IReadOnlyList<TrialBalanceRowResponse> Rows,
    TrialBalanceTotalsResponse Totals,
    string? NextCursor,
    DateTimeOffset AsOf)
{
    public static TrialBalanceResponse From(TrialBalanceView v)
    {
        ArgumentNullException.ThrowIfNull(v);
        static string F(decimal d) => DecimalText.Format(d);
        return new(
            v.LedgerId, v.FromDate, v.ToDate, v.Currency,
            v.Rows.Select(r => new TrialBalanceRowResponse(
                r.AccountId, r.AccountCode, r.AccountName, F(r.OpeningDebit), F(r.OpeningCredit), F(r.PeriodDebit), F(r.PeriodCredit), F(r.ClosingDebit), F(r.ClosingCredit))).ToList(),
            new TrialBalanceTotalsResponse(F(v.Totals.OpeningDebit), F(v.Totals.OpeningCredit), F(v.Totals.PeriodDebit), F(v.Totals.PeriodCredit), F(v.Totals.ClosingDebit), F(v.Totals.ClosingCredit)),
            v.NextCursor,
            v.AsOf);
    }
}

internal static class FinanceRequestMapper
{
    private const int AmountScale = 8;
    private const int RateScale = 12;

    public static IReadOnlyList<PostingLine> ToPostingLines(IReadOnlyList<JournalLineRequest>? lines)
    {
        if (lines is null)
        {
            return [];
        }

        return lines.Select((l, i) =>
        {
            var p = $"lines[{i}].";
            return new PostingLine(
                l.AccountId,
                l.DimensionValueIds ?? [],
                Amount(l.Debit, p + "debit") ?? 0m,
                Amount(l.Credit, p + "credit") ?? 0m,
                l.Description,
                l.TransactionCurrency,
                Amount(l.TransactionDebit, p + "transactionDebit"),
                Amount(l.TransactionCredit, p + "transactionCredit"),
                string.IsNullOrEmpty(l.ExchangeRate) ? null : DecimalText.Parse(l.ExchangeRate, p + "exchangeRate", RateScale),
                l.RateQuoteBasis,
                l.RateType,
                l.RateDate);
        }).ToList();
    }

    private static decimal? Amount(string? text, string field) => string.IsNullOrEmpty(text) ? null : DecimalText.Parse(text, field, AmountScale);
}
