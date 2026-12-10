using Erp.Core.Modules.Finance.Contracts;

namespace Erp.Core.Modules.Finance.Application.Ports;

public interface IFinanceExtendedStore
{
    Task<IReadOnlyList<PostingMappingRuleDto>> ListMappingsAsync(string? regimeId, int limit, CancellationToken ct);
    Task<PostingMappingRuleDto?> GetMappingAsync(Guid id, CancellationToken ct);
    Task InsertMappingAsync(PostingMappingRuleDto rule, CancellationToken ct);
    Task ActivateMappingAsync(PostingMappingRuleDto rule, Guid approvedBy, CancellationToken ct);

    Task<IReadOnlyList<RecurringTemplateDto>> ListRecurringAsync(int limit, CancellationToken ct);
    Task<RecurringTemplateDto?> GetRecurringAsync(Guid id, CancellationToken ct);
    Task InsertRecurringAsync(RecurringTemplateDto tpl, CancellationToken ct);
    Task UpdateRecurringStatusAsync(RecurringTemplateDto tpl, string status, Guid? approvedBy, string? lastRunPeriodKey, CancellationToken ct);

    Task<IReadOnlyList<CashflowPolicyDto>> ListCashflowPoliciesAsync(Guid? ledgerId, CancellationToken ct);
    Task InsertCashflowPolicyAsync(CashflowPolicyDto policy, CancellationToken ct);
    Task ActivateCashflowPolicyAsync(Guid id, long expectedVersion, Guid approvedBy, CancellationToken ct);

    Task<IReadOnlyList<FxRevaluationRunDto>> ListFxRevalsAsync(Guid? ledgerId, int limit, CancellationToken ct);
    Task<FxRevaluationRunDto?> GetFxRevalAsync(Guid id, CancellationToken ct);
    Task InsertFxRevalAsync(FxRevaluationRunDto run, decimal buyRate, decimal sellRate, decimal netGainLoss, CancellationToken ct);
    Task MarkFxRevalPostedAsync(FxRevaluationRunDto run, Guid journalId, Guid? clearingJournalId, Guid postedBy, CancellationToken ct);

    Task<IReadOnlyList<StatutoryReportRunDto>> ListStatutoryReportsAsync(string? regimeId, int limit, CancellationToken ct);
    Task<StatutoryReportRunDto?> GetStatutoryReportAsync(Guid id, CancellationToken ct);
    Task InsertStatutoryReportAsync(StatutoryReportRunDto run, CancellationToken ct);
    Task ApproveStatutoryReportAsync(StatutoryReportRunDto run, Guid approvedBy, CancellationToken ct);

    Task<IReadOnlyList<ClosingEntryRunDto>> ListClosingRunsAsync(Guid? ledgerId, int limit, CancellationToken ct);
    Task<ClosingEntryRunDto?> GetClosingRunAsync(Guid id, CancellationToken ct);
    Task InsertClosingRunAsync(ClosingEntryRunDto run, decimal netResult, CancellationToken ct);
    Task MarkClosingPostedAsync(ClosingEntryRunDto run, Guid journalId, Guid postedBy, Guid? approvedBy, CancellationToken ct);

    Task<IReadOnlyList<InterbranchTransactionDto>> ListInterbranchAsync(int limit, CancellationToken ct);
    Task<InterbranchTransactionDto?> GetInterbranchAsync(Guid id, CancellationToken ct);
    Task InsertInterbranchAsync(InterbranchTransactionDto tx, decimal amount, CancellationToken ct);
    Task ReconcileInterbranchAsync(InterbranchTransactionDto tx, Guid approvedBy, CancellationToken ct);

    Task<IReadOnlyList<ReportTranslationRunDto>> ListTranslationsAsync(Guid? ledgerId, int limit, CancellationToken ct);
    Task InsertTranslationAsync(ReportTranslationRunDto run, decimal closeRate, decimal avgRate, decimal histRate, decimal diff, CancellationToken ct);

    Task<IReadOnlyList<ProvisionEntryDto>> ListProvisionsAsync(Guid? ledgerId, int limit, CancellationToken ct);
    Task<ProvisionEntryDto?> GetProvisionAsync(Guid id, CancellationToken ct);
    Task InsertProvisionAsync(ProvisionEntryDto entry, decimal amount, CancellationToken ct);
    Task UpdateProvisionAsync(ProvisionEntryDto entry, string status, Guid? approvedBy, Guid? postedBy, Guid? journalId, CancellationToken ct);
}
