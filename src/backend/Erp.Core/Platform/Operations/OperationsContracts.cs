namespace Erp.Core.Platform.Operations;

public sealed record PrivacyConsentDto(Guid Id, string SubjectRef, string PurposeCode, string ConsentVersion, bool Granted, string ProofHash, DateTimeOffset RecordedAt, DateTimeOffset? WithdrawnAt, long Version);
public sealed record PrivacyDsrDto(Guid Id, string RequestNo, string SubjectRef, string RequestKind, bool PreservesStatutoryFinance, DateTimeOffset SlaDueAt, string Status, string? ResolutionNote, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record PrivacyBreachDto(Guid Id, string IncidentNo, string Severity, string AffectedSummary, DateTimeOffset DiscoveredAt, DateTimeOffset NotifyDeadlineAt, string Status, Guid RecordedBy, Guid? ApprovedBy, DateTimeOffset? NotifiedAt, long Version);
public sealed record PrivacyDpaDto(Guid Id, string ProcessorName, string RoleKind, string ScopeSummary, DateOnly SignedDate, string Status, long Version);
public sealed record ImportJobDto(Guid Id, string EntityType, string TemplateCode, string SourceFilename, string SourceSha256, string Mode, long TotalRows, long ErrorRows, string ErrorsJson, string Status, Guid CreatedBy, Guid? CommittedBy, long Version);
public sealed record OpsAlertRuleDto(Guid Id, string MetricKey, string ThresholdText, string OwnerTeam, string Status, long Version);
public sealed record OpsBackupRestoreDto(Guid Id, string BackupRef, DateTimeOffset PitrTargetAt, string ChecksumSha256, string Status, Guid RequestedBy, Guid? ApprovedBy, Guid? ExecutedBy, long Version);
public sealed record OpsQuotaPolicyDto(Guid Id, long RpmLimit, long BurstLimit, long ConcurrencyLimit, Guid UpdatedBy, long Version);
public sealed record OpsFailoverDrillDto(Guid Id, string CellId, string TargetRegion, string Mode, long RpoTargetSec, long RtoTargetSec, string FencingToken, string Status, Guid RequestedBy, Guid? ApprovedBy, long Version);
public sealed record OpsSecurityEvidenceDto(Guid Id, string ArtifactKind, string ArtifactRef, long BlockerCount, string? ExceptionReason, DateTimeOffset? ExceptionExpiresAt, string Status, Guid RecordedBy, Guid? ApprovedBy, long Version);
public sealed record UxWorkspacePreferenceDto(Guid UserId, string Density, string PinnedRoutesJson, string OnboardingStepsJson, long Version);
public sealed record OutboxSummaryDto(Guid EventId, string EventType, string StreamId, string Status, int Attempts, DateTimeOffset CreatedAt);
public sealed record JobSummaryDto(Guid Id, string JobType, string Status, int Attempts, DateTimeOffset RunAt);
