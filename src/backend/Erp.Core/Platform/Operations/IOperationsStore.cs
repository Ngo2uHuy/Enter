namespace Erp.Core.Platform.Operations;

public interface IOperationsStore
{
    Task<IReadOnlyList<PrivacyConsentDto>> ListConsentsAsync(int limit, CancellationToken ct);
    Task InsertConsentAsync(PrivacyConsentDto c, Guid recordedBy, CancellationToken ct);
    Task<IReadOnlyList<PrivacyDsrDto>> ListDsrsAsync(int limit, CancellationToken ct);
    Task<PrivacyDsrDto?> GetDsrAsync(Guid id, CancellationToken ct);
    Task InsertDsrAsync(PrivacyDsrDto d, CancellationToken ct);
    Task UpdateDsrAsync(PrivacyDsrDto d, CancellationToken ct);
    Task<IReadOnlyList<PrivacyBreachDto>> ListBreachesAsync(int limit, CancellationToken ct);
    Task<PrivacyBreachDto?> GetBreachAsync(Guid id, CancellationToken ct);
    Task InsertBreachAsync(PrivacyBreachDto b, CancellationToken ct);
    Task UpdateBreachAsync(PrivacyBreachDto b, CancellationToken ct);
    Task<IReadOnlyList<PrivacyDpaDto>> ListDpasAsync(int limit, CancellationToken ct);

    Task<IReadOnlyList<ImportJobDto>> ListImportJobsAsync(int limit, CancellationToken ct);
    Task<ImportJobDto?> GetImportJobAsync(Guid id, CancellationToken ct);
    Task InsertImportJobAsync(ImportJobDto j, CancellationToken ct);
    Task UpdateImportJobAsync(ImportJobDto j, CancellationToken ct);
    Task<IReadOnlyList<OutboxSummaryDto>> ListOutboxAsync(int limit, CancellationToken ct);
    Task<IReadOnlyList<JobSummaryDto>> ListJobsAsync(int limit, CancellationToken ct);

    Task<IReadOnlyList<OpsAlertRuleDto>> ListAlertRulesAsync(int limit, CancellationToken ct);
    Task InsertAlertRuleAsync(OpsAlertRuleDto r, CancellationToken ct);
    Task<IReadOnlyList<OpsBackupRestoreDto>> ListBackupRestoresAsync(int limit, CancellationToken ct);
    Task<OpsBackupRestoreDto?> GetBackupRestoreAsync(Guid id, CancellationToken ct);
    Task InsertBackupRestoreAsync(OpsBackupRestoreDto r, CancellationToken ct);
    Task UpdateBackupRestoreAsync(OpsBackupRestoreDto r, CancellationToken ct);
    Task<OpsQuotaPolicyDto?> GetQuotaPolicyAsync(CancellationToken ct);
    Task UpsertQuotaPolicyAsync(OpsQuotaPolicyDto q, CancellationToken ct);
    Task<IReadOnlyList<OpsFailoverDrillDto>> ListFailoverDrillsAsync(int limit, CancellationToken ct);
    Task<OpsFailoverDrillDto?> GetFailoverDrillAsync(Guid id, CancellationToken ct);
    Task InsertFailoverDrillAsync(OpsFailoverDrillDto d, CancellationToken ct);
    Task UpdateFailoverDrillAsync(OpsFailoverDrillDto d, CancellationToken ct);
    Task<IReadOnlyList<OpsSecurityEvidenceDto>> ListSecurityEvidenceAsync(int limit, CancellationToken ct);
    Task<OpsSecurityEvidenceDto?> GetSecurityEvidenceAsync(Guid id, CancellationToken ct);
    Task InsertSecurityEvidenceAsync(OpsSecurityEvidenceDto e, CancellationToken ct);
    Task UpdateSecurityEvidenceAsync(OpsSecurityEvidenceDto e, CancellationToken ct);

    Task<UxWorkspacePreferenceDto?> GetWorkspacePrefAsync(Guid userId, CancellationToken ct);
    Task UpsertWorkspacePrefAsync(UxWorkspacePreferenceDto p, CancellationToken ct);
}
