using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.EnterpriseGroup.Contracts;

[Capability("ICO-01"), Capability("ICO-02"), Capability("ICO-03"), Capability("ICO-04"), Capability("ICO-05"), Capability("ICO-06"), Capability("ICO-07")]
[Capability("CON-01"), Capability("CON-02"), Capability("CON-03"), Capability("CON-04"), Capability("CON-05"), Capability("CON-06"), Capability("CON-07"), Capability("CON-08")]
[Capability("EPM-01"), Capability("EPM-02"), Capability("EPM-03"), Capability("EPM-04"), Capability("EPM-05"), Capability("EPM-06"), Capability("EPM-07")]
[Capability("GRC-01"), Capability("GRC-02"), Capability("GRC-03"), Capability("GRC-04"), Capability("GRC-05"), Capability("GRC-06")]
public static class EnterpriseGroupPermissions
{
    public static readonly PermissionKey IcoManage = new("ico.transaction.manage");
    public static readonly PermissionKey IcoApprove = new("ico.settlement.approve");
    public static readonly PermissionKey ConManage = new("con.package.manage");
    public static readonly PermissionKey ConApprove = new("con.package.approve");
    public static readonly PermissionKey EpmManage = new("epm.scenario.manage");
    public static readonly PermissionKey EpmLock = new("epm.scenario.lock");
    public static readonly PermissionKey GrcManage = new("grc.enterprise.manage");
    public static readonly PermissionKey GrcVerify = new("grc.enterprise.verify");
}

public sealed class EnterpriseGroupPermissionModule : IPermissionModule
{
    public string ModuleCode => "CON";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(EnterpriseGroupPermissions.IcoManage, "ICO-02", "Manage intercompany orders, transfers and recharges", false),
        new(EnterpriseGroupPermissions.IcoApprove, "ICO-07", "Approve intercompany netting and settlement", true),
        new(EnterpriseGroupPermissions.ConManage, "CON-03", "Collect consolidation packages and eliminations", false),
        new(EnterpriseGroupPermissions.ConApprove, "CON-07", "Approve consolidation journals and packages", true),
        new(EnterpriseGroupPermissions.EpmManage, "EPM-01", "Create EPM plans, forecasts and KPI scorecards", false),
        new(EnterpriseGroupPermissions.EpmLock, "EPM-05", "Approve and lock EPM plan submissions", true),
        new(EnterpriseGroupPermissions.GrcManage, "GRC-01", "Manage enterprise risk, audit and legal hold records", false),
        new(EnterpriseGroupPermissions.GrcVerify, "GRC-03", "Verify control testing and audit remediation", true)
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record IcTransactionDto(Guid Id, string IcRefNo, string TxKind, Guid CounterpartyCompanyId, string CurrencyCode, string DueToAmount, string DueFromAmount, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record ConPackageDto(Guid Id, string GroupCode, string PeriodYm, Guid EntityCompanyId, string OwnershipPct, string LocalCurrency, string GroupCurrency, string CtaAdjustment, string IcEliminationDebit, string IcEliminationCredit, string NciAmount, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record EpmScenarioDto(Guid Id, string ScenarioCode, string PlanKind, int FiscalYear, string RevenueTarget, string EbitdaTarget, string CapexLimit, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record GrcRiskControlDto(Guid Id, string RecordKind, string Code, string Title, string Severity, bool LegalHoldActive, string Status, Guid OwnerUserId, Guid? VerifiedBy, long Version);
