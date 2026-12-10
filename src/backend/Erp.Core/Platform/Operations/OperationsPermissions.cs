using Erp.Core.Platform.Authorization;

namespace Erp.Core.Platform.Operations;

public static class OperationsPermissions
{
    public static readonly PermissionKey PrivacyConsentView = new("grc.privacy.consent.view");
    public static readonly PermissionKey PrivacyConsentConfigure = new("grc.privacy.consent.configure");
    public static readonly PermissionKey PrivacyDsrView = new("grc.privacy.dsr.view");
    public static readonly PermissionKey PrivacyDsrCreate = new("grc.privacy.dsr.create");
    public static readonly PermissionKey PrivacyDsrProcess = new("grc.privacy.dsr.process");
    public static readonly PermissionKey PrivacyDsrApprove = new("grc.privacy.dsr.approve");
    public static readonly PermissionKey PrivacyBreachRecord = new("grc.privacy.breach.record");
    public static readonly PermissionKey PrivacyBreachNotify = new("grc.privacy.breach.notify");
    public static readonly PermissionKey PrivacyDpaView = new("grc.privacy.dpa.view");

    public static readonly PermissionKey ImportView = new("int.import.view");
    public static readonly PermissionKey ImportDryRun = new("int.import.dry_run");
    public static readonly PermissionKey ImportCommit = new("int.import.commit");
    public static readonly PermissionKey ExportRun = new("int.export.run");
    public static readonly PermissionKey TemplateConfigure = new("int.template.configure");
    public static readonly PermissionKey OutboxView = new("int.outbox.view");
    public static readonly PermissionKey OutboxRetry = new("int.outbox.retry");

    public static readonly PermissionKey DeployView = new("ops.deploy.view");
    public static readonly PermissionKey DeployExecute = new("ops.deploy.execute");
    public static readonly PermissionKey MigrationApprove = new("ops.migration.approve");
    public static readonly PermissionKey ObservabilityView = new("ops.observability.view");
    public static readonly PermissionKey AlertConfigure = new("ops.alert.configure");
    public static readonly PermissionKey AuditLogView = new("ops.audit_log.view");
    public static readonly PermissionKey AuditLogExport = new("ops.audit_log.export");
    public static readonly PermissionKey BackupView = new("ops.backup.view");
    public static readonly PermissionKey RestoreRequest = new("ops.restore.request");
    public static readonly PermissionKey RestoreApprove = new("ops.restore.approve");
    public static readonly PermissionKey RestoreExecute = new("ops.restore.execute");
    public static readonly PermissionKey KeysManage = new("ops.keys.manage");
    public static readonly PermissionKey QuotaView = new("ops.quota.view");
    public static readonly PermissionKey QuotaConfigure = new("ops.quota.configure");
    public static readonly PermissionKey RateLimitConfigure = new("ops.ratelimit.configure");
    public static readonly PermissionKey JobView = new("ops.job.view");
    public static readonly PermissionKey JobRetry = new("ops.job.retry");
    public static readonly PermissionKey JobCancel = new("ops.job.cancel");
    public static readonly PermissionKey FailoverRequest = new("ops.failover.request");
    public static readonly PermissionKey FailoverApprove = new("ops.failover.approve");
    public static readonly PermissionKey FailoverExecute = new("ops.failover.execute");
    public static readonly PermissionKey SecurityScanView = new("ops.security_scan.view");
    public static readonly PermissionKey SbomView = new("ops.sbom.view");
    public static readonly PermissionKey SecurityExceptionApprove = new("ops.security_exception.approve");

    public static readonly PermissionKey WorkspaceView = new("uxd.workspace.view");
    public static readonly PermissionKey WorkspaceConfigure = new("uxd.workspace.configure");
    public static readonly PermissionKey OnboardingView = new("uxd.onboarding.view");
    public static readonly PermissionKey OnboardingConfigure = new("uxd.onboarding.configure");
}
