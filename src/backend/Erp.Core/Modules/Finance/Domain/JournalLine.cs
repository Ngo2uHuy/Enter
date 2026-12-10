using Erp.BuildingBlocks.Scope;

namespace Erp.Core.Modules.Finance.Domain;

/// <summary>Input dòng journal đã tính (functional amount đã làm tròn theo minor unit ledger currency).</summary>
public sealed record JournalLineData(
    Guid AccountId,
    Guid? DimensionSetId,
    string? Description,
    decimal Debit,
    decimal Credit,
    string TransactionCurrency,
    decimal TransactionDebit,
    decimal TransactionCredit,
    int TransactionScale,
    decimal ExchangeRate,
    string RateQuoteBasis,
    string? RateType,
    DateOnly? RateDate);

/// <summary>Dòng journal; partition theo posting_date của header (DECISIONS §3). Bất biến khi header posted (DB guard).</summary>
public sealed class JournalLine : ICompanyScopedEntity
{
    private JournalLine()
    {
    }

    internal JournalLine(Journal journal, long lineNo, JournalLineData data, DateTimeOffset now)
    {
        TenantId = journal.TenantId;
        CompanyId = journal.CompanyId;
        PostingDate = journal.PostingDate;
        JournalId = journal.Id;
        LedgerId = journal.LedgerId;
        LineNo = lineNo;
        FunctionalScale = journal.FunctionalScale;
        CreatedAt = now;
        Apply(data);
    }

    public Guid TenantId { get; private set; }
    public Guid CompanyId { get; private set; }
    public DateOnly PostingDate { get; private set; }
    public Guid JournalId { get; private set; }
    public long LineNo { get; private set; }
    public Guid LedgerId { get; private set; }
    public Guid AccountId { get; private set; }
    public Guid? DimensionSetId { get; private set; }
    public string? Description { get; private set; }
    public decimal Debit { get; private set; }
    public decimal Credit { get; private set; }
    public int FunctionalScale { get; private set; }
    public string TransactionCurrency { get; private set; } = string.Empty;
    public decimal TransactionDebit { get; private set; }
    public decimal TransactionCredit { get; private set; }
    public int TransactionScale { get; private set; }
    public decimal ExchangeRate { get; private set; }
    public string RateQuoteBasis { get; private set; } = string.Empty;
    public string? RateType { get; private set; }
    public DateOnly? RateDate { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    internal void Apply(JournalLineData data)
    {
        AccountId = data.AccountId;
        DimensionSetId = data.DimensionSetId;
        Description = data.Description;
        Debit = data.Debit;
        Credit = data.Credit;
        TransactionCurrency = data.TransactionCurrency;
        TransactionDebit = data.TransactionDebit;
        TransactionCredit = data.TransactionCredit;
        TransactionScale = data.TransactionScale;
        ExchangeRate = data.ExchangeRate;
        RateQuoteBasis = data.RateQuoteBasis;
        RateType = data.RateType;
        RateDate = data.RateDate;
    }

    internal JournalLineData ToReversedData()
        => new(AccountId, DimensionSetId, Description, Credit, Debit, TransactionCurrency, TransactionCredit, TransactionDebit,
            TransactionScale, ExchangeRate, RateQuoteBasis, RateType, RateDate);
}
