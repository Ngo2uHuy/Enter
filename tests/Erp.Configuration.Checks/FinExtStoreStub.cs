using Erp.Core.Modules.Finance.Application.Ports;

namespace Erp.Core.Modules.Finance.Contracts;

internal sealed class FinExtStoreStub : IFinanceExtendedStore
{
    private readonly Dictionary<Guid, StatutoryReportRunDto> _stat = [];
    private readonly Dictionary<Guid, ProvisionEntryDto> _prov = [];
    public Task<IReadOnlyList<PostingMappingRuleDto>> ListMappingsAsync(string? r, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PostingMappingRuleDto>>([]);
    public Task<PostingMappingRuleDto?> GetMappingAsync(Guid id, CancellationToken ct) => Task.FromResult<PostingMappingRuleDto?>(null);
    public Task InsertMappingAsync(PostingMappingRuleDto r, CancellationToken ct) => Task.CompletedTask;
    public Task ActivateMappingAsync(PostingMappingRuleDto r, Guid by, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<RecurringTemplateDto>> ListRecurringAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<RecurringTemplateDto>>([]);
    public Task<RecurringTemplateDto?> GetRecurringAsync(Guid id, CancellationToken ct) => Task.FromResult<RecurringTemplateDto?>(null);
    public Task InsertRecurringAsync(RecurringTemplateDto t, CancellationToken ct) => Task.CompletedTask;
    public Task UpdateRecurringStatusAsync(RecurringTemplateDto t, string st, Guid? by, string? lr, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<CashflowPolicyDto>> ListCashflowPoliciesAsync(Guid? lid, CancellationToken ct) => Task.FromResult<IReadOnlyList<CashflowPolicyDto>>([]);
    public Task InsertCashflowPolicyAsync(CashflowPolicyDto p, CancellationToken ct) => Task.CompletedTask;
    public Task ActivateCashflowPolicyAsync(Guid id, long v, Guid by, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<FxRevaluationRunDto>> ListFxRevalsAsync(Guid? lid, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<FxRevaluationRunDto>>([]);
    public Task<FxRevaluationRunDto?> GetFxRevalAsync(Guid id, CancellationToken ct) => Task.FromResult<FxRevaluationRunDto?>(null);
    public Task InsertFxRevalAsync(FxRevaluationRunDto r, decimal b, decimal s, decimal n, CancellationToken ct) => Task.CompletedTask;
    public Task MarkFxRevalPostedAsync(FxRevaluationRunDto r, Guid j, Guid? c, Guid by, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<StatutoryReportRunDto>> ListStatutoryReportsAsync(string? r, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<StatutoryReportRunDto>>(_stat.Values.ToList());
    public Task<StatutoryReportRunDto?> GetStatutoryReportAsync(Guid id, CancellationToken ct) => Task.FromResult(_stat.GetValueOrDefault(id));
    public Task InsertStatutoryReportAsync(StatutoryReportRunDto r, CancellationToken ct) { _stat[r.Id] = r; return Task.CompletedTask; }
    public Task ApproveStatutoryReportAsync(StatutoryReportRunDto r, Guid by, CancellationToken ct) { _stat[r.Id] = r with { Status = "approved", ApprovedBy = by, Version = r.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<ClosingEntryRunDto>> ListClosingRunsAsync(Guid? lid, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ClosingEntryRunDto>>([]);
    public Task<ClosingEntryRunDto?> GetClosingRunAsync(Guid id, CancellationToken ct) => Task.FromResult<ClosingEntryRunDto?>(null);
    public Task InsertClosingRunAsync(ClosingEntryRunDto r, decimal n, CancellationToken ct) => Task.CompletedTask;
    public Task MarkClosingPostedAsync(ClosingEntryRunDto r, Guid j, Guid pb, Guid? ab, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<InterbranchTransactionDto>> ListInterbranchAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<InterbranchTransactionDto>>([]);
    public Task<InterbranchTransactionDto?> GetInterbranchAsync(Guid id, CancellationToken ct) => Task.FromResult<InterbranchTransactionDto?>(null);
    public Task InsertInterbranchAsync(InterbranchTransactionDto t, decimal a, CancellationToken ct) => Task.CompletedTask;
    public Task ReconcileInterbranchAsync(InterbranchTransactionDto t, Guid by, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<ReportTranslationRunDto>> ListTranslationsAsync(Guid? lid, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ReportTranslationRunDto>>([]);
    public Task InsertTranslationAsync(ReportTranslationRunDto r, decimal c, decimal a, decimal h, decimal d, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<ProvisionEntryDto>> ListProvisionsAsync(Guid? lid, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ProvisionEntryDto>>(_prov.Values.ToList());
    public Task<ProvisionEntryDto?> GetProvisionAsync(Guid id, CancellationToken ct) => Task.FromResult(_prov.GetValueOrDefault(id));
    public Task InsertProvisionAsync(ProvisionEntryDto e, decimal a, CancellationToken ct) { _prov[e.Id] = e; return Task.CompletedTask; }
    public Task UpdateProvisionAsync(ProvisionEntryDto e, string st, Guid? ab, Guid? pb, Guid? j, CancellationToken ct) { _prov[e.Id] = e with { Status = st, ApprovedBy = ab, PostedBy = pb, JournalId = j, Version = e.Version + 1 }; return Task.CompletedTask; }
}
