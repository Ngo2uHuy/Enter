using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.EnterpriseExtensions.Contracts;

[Capability("FND-08"), Capability("FND-09"), Capability("IAM-06"), Capability("IAM-07"), Capability("IAM-08"), Capability("IAM-09"), Capability("MDM-09")]
[Capability("WFL-06"), Capability("WFL-07"), Capability("DOC-07"), Capability("CRM-08"), Capability("SAL-09"), Capability("SAL-10"), Capability("PUR-10")]
[Capability("INV-11"), Capability("INV-12"), Capability("WMS-07"), Capability("FIN-13"), Capability("FIN-14"), Capability("FIN-15")]
[Capability("AR-08"), Capability("AP-08"), Capability("CAS-08"), Capability("CAS-09"), Capability("TAX-07"), Capability("TAX-13"), Capability("AST-07"), Capability("AST-08")]
[Capability("BUD-07"), Capability("BUD-08"), Capability("CST-07"), Capability("CST-08"), Capability("PLN-06"), Capability("PLN-07"), Capability("MFG-08"), Capability("MFG-09")]
[Capability("QMS-05"), Capability("QMS-06"), Capability("QMS-07"), Capability("MNT-06"), Capability("MNT-07"), Capability("HRM-08"), Capability("HRM-09"), Capability("PAY-07")]
[Capability("PRJ-06"), Capability("PRJ-07"), Capability("PRJ-08"), Capability("SVC-07"), Capability("RET-06"), Capability("RET-07"), Capability("SCM-05"), Capability("SCM-06"), Capability("SCM-07")]
[Capability("INT-06"), Capability("INT-07"), Capability("INT-08"), Capability("INT-09"), Capability("BIA-05"), Capability("BIA-06"), Capability("BIA-07")]
[Capability("OPS-06"), Capability("OPS-07"), Capability("EXT-03"), Capability("EXT-04"), Capability("EXT-06"), Capability("EXT-07"), Capability("CFG-14"), Capability("WEB-11")]
public static class EnterpriseExtPermissions
{
    public static readonly PermissionKey CellPlacementManage = new("ent.cell_placement.manage");
    public static readonly PermissionKey BreakGlassRequest = new("ent.break_glass.request");
    public static readonly PermissionKey BreakGlassApprove = new("ent.break_glass.approve");
    public static readonly PermissionKey EnterpriseLedgerManage = new("ent.ledger_item.manage");
    public static readonly PermissionKey EnterpriseLedgerApprove = new("ent.ledger_item.approve");
}

public sealed class EnterpriseExtPermissionModule : IPermissionModule
{
    public string ModuleCode => "EPM";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(EnterpriseExtPermissions.CellPlacementManage, "FND-08", "Manage tenant cell placement, routing version and legal hold", true),
        new(EnterpriseExtPermissions.BreakGlassRequest, "IAM-09", "Request time-bound break-glass access", true),
        new(EnterpriseExtPermissions.BreakGlassApprove, "IAM-09", "Approve time-bound break-glass access", true),
        new(EnterpriseExtPermissions.EnterpriseLedgerManage, "FIN-13", "Manage parallel books, leases, transfer pricing and CAPA", false),
        new(EnterpriseExtPermissions.EnterpriseLedgerApprove, "QMS-05", "Approve enterprise ledger items, CAPA and cutovers", true)
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record TenantCellPlacementDto(Guid Id, string CellCode, string RegionCode, long RoutingVersion, int RetentionMonths, bool LegalHoldActive, string Status, long Version);
public sealed record BreakGlassGrantDto(Guid Id, Guid GranteeUserId, string PermissionKey, string Reason, int DurationMinutes, string Status, Guid RequestedBy, Guid? ApprovedBy, long Version);
public sealed record EnterpriseLedgerItemDto(Guid Id, string CapabilityId, string DomainKind, string ReferenceNo, string CurrencyCode, string PrincipalAmount, string AdjustmentAmount, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
