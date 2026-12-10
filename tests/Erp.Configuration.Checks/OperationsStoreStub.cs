using Erp.Core.Platform.Operations;

namespace Erp.Configuration.Checks;

internal sealed class OperationsStoreStub : IOperationsStore
{
    public List<PrivacyConsentDto> Consents { get; } = [];
    public Dictionary<Guid, PrivacyDsrDto> Dsrs { get; } = [];
    public Dictionary<Guid, PrivacyBreachDto> Breaches { get; } = [];
    public List<PrivacyDpaDto> Dpas { get; } = [];
    public Dictionary<Guid, ImportJobDto> Imports { get; } = [];
    public List<OpsAlertRuleDto> Alerts { get; } = [];
    public Dictionary<Guid, OpsBackupRestoreDto> Restores { get; } = [];
    public OpsQuotaPolicyDto? Quota { get; set; }
    public Dictionary<Guid, OpsFailoverDrillDto> Drills { get; } = [];
    public Dictionary<Guid, OpsSecurityEvidenceDto> Sec { get; } = [];
    public Dictionary<Guid, UxWorkspacePreferenceDto> Prefs { get; } = [];

    public Task<IReadOnlyList<PrivacyConsentDto>> ListConsentsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PrivacyConsentDto>>(Consents);
    public Task InsertConsentAsync(PrivacyConsentDto c, Guid by, CancellationToken ct) { Consents.Add(c); return Task.CompletedTask; }
    public Task<IReadOnlyList<PrivacyDsrDto>> ListDsrsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PrivacyDsrDto>>([.. Dsrs.Values]);
    public Task<PrivacyDsrDto?> GetDsrAsync(Guid id, CancellationToken ct) => Task.FromResult(Dsrs.GetValueOrDefault(id));
    public Task InsertDsrAsync(PrivacyDsrDto d, CancellationToken ct) { Dsrs[d.Id] = d; return Task.CompletedTask; }
    public Task UpdateDsrAsync(PrivacyDsrDto d, CancellationToken ct) { Dsrs[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<PrivacyBreachDto>> ListBreachesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PrivacyBreachDto>>([.. Breaches.Values]);
    public Task<PrivacyBreachDto?> GetBreachAsync(Guid id, CancellationToken ct) => Task.FromResult(Breaches.GetValueOrDefault(id));
    public Task InsertBreachAsync(PrivacyBreachDto b, CancellationToken ct) { Breaches[b.Id] = b; return Task.CompletedTask; }
    public Task UpdateBreachAsync(PrivacyBreachDto b, CancellationToken ct) { Breaches[b.Id] = b with { Version = b.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<PrivacyDpaDto>> ListDpasAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PrivacyDpaDto>>(Dpas);
    public Task<IReadOnlyList<ImportJobDto>> ListImportJobsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ImportJobDto>>([.. Imports.Values]);
    public Task<ImportJobDto?> GetImportJobAsync(Guid id, CancellationToken ct) => Task.FromResult(Imports.GetValueOrDefault(id));
    public Task InsertImportJobAsync(ImportJobDto j, CancellationToken ct) { Imports[j.Id] = j; return Task.CompletedTask; }
    public Task UpdateImportJobAsync(ImportJobDto j, CancellationToken ct) { Imports[j.Id] = j with { Version = j.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<OutboxSummaryDto>> ListOutboxAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<OutboxSummaryDto>>([]);
    public Task<IReadOnlyList<JobSummaryDto>> ListJobsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<JobSummaryDto>>([]);
    public Task<IReadOnlyList<OpsAlertRuleDto>> ListAlertRulesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<OpsAlertRuleDto>>(Alerts);
    public Task InsertAlertRuleAsync(OpsAlertRuleDto r, CancellationToken ct) { Alerts.Add(r); return Task.CompletedTask; }
    public Task<IReadOnlyList<OpsBackupRestoreDto>> ListBackupRestoresAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<OpsBackupRestoreDto>>([.. Restores.Values]);
    public Task<OpsBackupRestoreDto?> GetBackupRestoreAsync(Guid id, CancellationToken ct) => Task.FromResult(Restores.GetValueOrDefault(id));
    public Task InsertBackupRestoreAsync(OpsBackupRestoreDto r, CancellationToken ct) { Restores[r.Id] = r; return Task.CompletedTask; }
    public Task UpdateBackupRestoreAsync(OpsBackupRestoreDto r, CancellationToken ct) { Restores[r.Id] = r with { Version = r.Version + 1 }; return Task.CompletedTask; }
    public Task<OpsQuotaPolicyDto?> GetQuotaPolicyAsync(CancellationToken ct) => Task.FromResult(Quota);
    public Task UpsertQuotaPolicyAsync(OpsQuotaPolicyDto q, CancellationToken ct) { Quota = q; return Task.CompletedTask; }
    public Task<IReadOnlyList<OpsFailoverDrillDto>> ListFailoverDrillsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<OpsFailoverDrillDto>>([.. Drills.Values]);
    public Task<OpsFailoverDrillDto?> GetFailoverDrillAsync(Guid id, CancellationToken ct) => Task.FromResult(Drills.GetValueOrDefault(id));
    public Task InsertFailoverDrillAsync(OpsFailoverDrillDto d, CancellationToken ct) { Drills[d.Id] = d; return Task.CompletedTask; }
    public Task UpdateFailoverDrillAsync(OpsFailoverDrillDto d, CancellationToken ct) { Drills[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<OpsSecurityEvidenceDto>> ListSecurityEvidenceAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<OpsSecurityEvidenceDto>>([.. Sec.Values]);
    public Task<OpsSecurityEvidenceDto?> GetSecurityEvidenceAsync(Guid id, CancellationToken ct) => Task.FromResult(Sec.GetValueOrDefault(id));
    public Task InsertSecurityEvidenceAsync(OpsSecurityEvidenceDto e, CancellationToken ct) { Sec[e.Id] = e; return Task.CompletedTask; }
    public Task UpdateSecurityEvidenceAsync(OpsSecurityEvidenceDto e, CancellationToken ct) { Sec[e.Id] = e with { Version = e.Version + 1 }; return Task.CompletedTask; }
    public Task<UxWorkspacePreferenceDto?> GetWorkspacePrefAsync(Guid uid, CancellationToken ct) => Task.FromResult(Prefs.GetValueOrDefault(uid));
    public Task UpsertWorkspacePrefAsync(UxWorkspacePreferenceDto p, CancellationToken ct) { Prefs[p.UserId] = p; return Task.CompletedTask; }
}
