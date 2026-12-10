using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Finance.Contracts;

/// <summary>Permission keys của Finance theo ERP-PERMISSION-MATRIX (FIN-02/03/06/07). Key là hợp đồng ổn định.</summary>
public static class FinancePermissions
{
    public static readonly PermissionKey LedgerView = new("fin.ledger.view");
    public static readonly PermissionKey LedgerConfigure = new("fin.ledger.configure");
    public static readonly PermissionKey AccountView = new("fin.account.view");
    public static readonly PermissionKey PeriodView = new("fin.period.view");
    public static readonly PermissionKey PeriodSoftClose = new("fin.period.soft_close");
    public static readonly PermissionKey PeriodHardClose = new("fin.period.hard_close");
    public static readonly PermissionKey PeriodReopenRequest = new("fin.period.reopen_request");
    public static readonly PermissionKey JournalView = new("fin.journal.view");
    public static readonly PermissionKey JournalCreate = new("fin.journal.create");
    public static readonly PermissionKey JournalEdit = new("fin.journal.edit");
    public static readonly PermissionKey JournalSubmit = new("fin.journal.submit");
    public static readonly PermissionKey JournalApprove = new("fin.journal.approve");
    public static readonly PermissionKey JournalPost = new("fin.journal.post");
    public static readonly PermissionKey JournalCancel = new("fin.journal.cancel");
    public static readonly PermissionKey JournalReverse = new("fin.journal.reverse");
    public static readonly PermissionKey JournalCorrect = new("fin.journal.correct");
    public static readonly PermissionKey PeriodReopen = new("fin.period.reopen");
    public static readonly PermissionKey PeriodAdjustInSoftClose = new("fin.period.adjust_in_softclose");
    public static readonly PermissionKey ReportView = new("fin.report.view");
    public static readonly PermissionKey ReportExport = new("fin.report.export");
    public static readonly PermissionKey ReportDrilldown = new("fin.report.drilldown");
    public static readonly PermissionKey PostingView = new("fin.posting.view");
    public static readonly PermissionKey PostingMappingConfigure = new("fin.posting.mapping.configure");
    public static readonly PermissionKey PostingMappingApprove = new("fin.posting.mapping.approve");
    public static readonly PermissionKey PostingRetry = new("fin.posting.retry");
    public static readonly PermissionKey RecurringView = new("fin.recurring.view");
    public static readonly PermissionKey RecurringCreate = new("fin.recurring.create");
    public static readonly PermissionKey RecurringEdit = new("fin.recurring.edit");
    public static readonly PermissionKey RecurringApprove = new("fin.recurring.approve");
    public static readonly PermissionKey RecurringRun = new("fin.recurring.run");
    public static readonly PermissionKey RecurringSuspend = new("fin.recurring.suspend");
    public static readonly PermissionKey CashflowView = new("fin.cashflow.view");
    public static readonly PermissionKey CashflowConfigure = new("fin.cashflow.configure");
    public static readonly PermissionKey CashflowExport = new("fin.cashflow.export");
    public static readonly PermissionKey FxRevalView = new("fin.fx_reval.view");
    public static readonly PermissionKey FxRevalRun = new("fin.fx_reval.run");
    public static readonly PermissionKey FxRevalPost = new("fin.fx_reval.post");
    public static readonly PermissionKey FxRevalReverse = new("fin.fx_reval.reverse");
    public static readonly PermissionKey StatutoryView = new("fin.statutory.view");
    public static readonly PermissionKey StatutoryGenerate = new("fin.statutory.generate");
    public static readonly PermissionKey StatutoryApprove = new("fin.statutory.approve");
    public static readonly PermissionKey StatutoryExport = new("fin.statutory.export");
    public static readonly PermissionKey StatutoryPrint = new("fin.statutory.print");
    public static readonly PermissionKey ClosingEntryPreview = new("fin.closing_entry.preview");
    public static readonly PermissionKey ClosingEntryPost = new("fin.closing_entry.post");
    public static readonly PermissionKey ClosingEntryReverse = new("fin.closing_entry.reverse");
    public static readonly PermissionKey BranchLedgerView = new("fin.branch_ledger.view");
    public static readonly PermissionKey BranchLedgerPost = new("fin.branch_ledger.post");
    public static readonly PermissionKey InterbranchReconcile = new("fin.interbranch.reconcile");
    public static readonly PermissionKey InterbranchApprove = new("fin.interbranch.approve");
    public static readonly PermissionKey TranslationView = new("fin.translation.view");
    public static readonly PermissionKey TranslationConfigure = new("fin.translation.configure");
    public static readonly PermissionKey TranslationRun = new("fin.translation.run");
    public static readonly PermissionKey TranslationPost = new("fin.translation.post");
    public static readonly PermissionKey ProvisionView = new("fin.provision.view");
    public static readonly PermissionKey ProvisionCalculate = new("fin.provision.calculate");
    public static readonly PermissionKey ProvisionApprove = new("fin.provision.approve");
    public static readonly PermissionKey ProvisionPost = new("fin.provision.post");
    public static readonly PermissionKey ProvisionReverse = new("fin.provision.reverse");
}
