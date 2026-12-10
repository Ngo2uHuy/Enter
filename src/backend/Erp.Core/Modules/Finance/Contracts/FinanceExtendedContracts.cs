namespace Erp.Core.Modules.Finance.Contracts;

public sealed record PostingMappingRuleDto(Guid Id, string EventType, string RegimeId, long VersionNo, string DebitRole,
    string CreditRole, string? TaxRole, string Description, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record RecurringTemplateDto(Guid Id, string Code, string Name, Guid LedgerId, string Frequency,
    bool AutoReverseNextPeriod, DateOnly NextRunDate, string LinesJson, string PolicyVersion, string Status,
    string? LastRunPeriodKey, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record CashflowPolicyDto(Guid Id, Guid LedgerId, string Method, long MappingVersion, string Status,
    Guid ProposedBy, Guid? ApprovedBy, long Version);

public sealed record FxRevaluationRunDto(Guid Id, Guid LedgerId, Guid FiscalPeriodId, DateOnly RevalDate, string CurrencyCode,
    string ClosingBuyRate, string ClosingSellRate, string PostingMode, string NetGainLoss, string Status,
    Guid? JournalId, Guid? ClearingJournalId, Guid CreatedBy, Guid? PostedBy, long Version);

public sealed record StatutoryReportRunDto(Guid Id, Guid LedgerId, string RegimeId, string ReportRole, int FiscalYear,
    DateOnly PeriodFrom, DateOnly PeriodTo, string PolicyVersion, string SnapshotSha256, string PayloadJson,
    string Status, Guid GeneratedBy, Guid? ApprovedBy, long Version);

public sealed record ClosingEntryRunDto(Guid Id, Guid LedgerId, Guid FiscalPeriodId, string ClosingKind,
    string NetResult, string Status, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, Guid? PostedBy, long Version);

public sealed record InterbranchTransactionDto(Guid Id, Guid SourceBranchId, Guid TargetBranchId, Guid LedgerId,
    DateOnly PostingDate, string TxKind, string Amount, string CurrencyCode, Guid? DueFromJournalId, Guid? DueToJournalId,
    bool Reconciled, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record ReportTranslationRunDto(Guid Id, Guid LedgerId, Guid FiscalPeriodId, string SourceCurrency,
    string TargetCurrency, string ClosingRate, string AverageRate, string HistoricalRate, string TranslationEquityDiff,
    string PolicyVersion, string PayloadJson, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record ProvisionEntryDto(Guid Id, Guid LedgerId, Guid FiscalPeriodId, string ProvisionKind,
    string BasisSummary, string Amount, string CurrencyCode, string PolicyVersion, string Status, Guid? JournalId,
    Guid CreatedBy, Guid? ApprovedBy, Guid? PostedBy, long Version);
