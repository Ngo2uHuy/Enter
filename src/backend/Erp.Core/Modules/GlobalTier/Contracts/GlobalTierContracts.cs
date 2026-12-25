using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.GlobalTier.Contracts;

[Capability("FND-10"), Capability("IAM-10"), Capability("MDM-10"), Capability("WFL-08"), Capability("DOC-08"), Capability("WMS-08")]
[Capability("FIN-16"), Capability("CAS-10"), Capability("TAX-08"), Capability("PLN-08"), Capability("MFG-10"), Capability("QMS-08")]
[Capability("MNT-08"), Capability("HRM-10"), Capability("PAY-08"), Capability("SVC-08"), Capability("RET-08"), Capability("SCM-08")]
[Capability("ICO-08"), Capability("CON-09"), Capability("CON-10"), Capability("EPM-08"), Capability("GRC-07"), Capability("GRC-08")]
[Capability("INT-10"), Capability("BIA-08"), Capability("OPS-09"), Capability("OPS-10"), Capability("EXT-08")]
public static class GlobalTierPermissions
{
    public static readonly PermissionKey ResidencyManage = new("global.residency.manage");
    public static readonly PermissionKey RestatementManage = new("global.restatement.manage");
    public static readonly PermissionKey RestatementApprove = new("global.restatement.approve");
    public static readonly PermissionKey AiGovernanceManage = new("global.ai_governance.manage");
    public static readonly PermissionKey CrossCellOperate = new("global.cross_cell.operate");
}

public sealed class GlobalTierPermissionModule : IPermissionModule
{
    public string ModuleCode => "OPS";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(GlobalTierPermissions.ResidencyManage, "FND-10", "Manage tenant data residency and release rings", true),
        new(GlobalTierPermissions.RestatementManage, "CON-10", "Prepare board packs and group restatements", false),
        new(GlobalTierPermissions.RestatementApprove, "CON-10", "Approve and lock group restatement packs", true),
        new(GlobalTierPermissions.AiGovernanceManage, "EXT-08", "Manage AI provider residency, consent and kill switch", true),
        new(GlobalTierPermissions.CrossCellOperate, "ICO-08", "Operate cross-cell, MHE/MES and discovery custody events", false)
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record DataResidencyPolicyDto(Guid Id, string PolicyCode, string AllowedRegions, string ReleaseRing, bool PrivilegedTicketRequired, string Status, long Version);
public sealed record GroupRestatementPackDto(Guid Id, string PackCode, string PeriodYm, int RestatementNo, string AsPublishedHash, string? RestatementReason, string EquityAdjustment, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record AiGovernancePolicyDto(Guid Id, string ProviderRegion, bool ConsentRequired, bool ExternalTransferAllowed, string MonthlyBudgetVnd, bool KillSwitchEnabled, string AssessmentKind, long Version);
public sealed record CrossCellEventDto(Guid Id, string CapabilityId, string CorrelationKey, long SequenceNo, string ManifestHash, string TargetRegion, string Status, long Version);
