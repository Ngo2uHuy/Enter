using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.MidMarketExtensions.Contracts;

[Capability("FND-07"), Capability("IAM-04"), Capability("IAM-05"), Capability("MDM-07"), Capability("MDM-08")]
[Capability("WFL-02"), Capability("WFL-03"), Capability("WFL-04"), Capability("WFL-05"), Capability("DOC-05")]
[Capability("CRM-05"), Capability("CRM-06"), Capability("CRM-07"), Capability("SAL-08")]
[Capability("PUR-02"), Capability("PUR-07"), Capability("PUR-08"), Capability("PUR-09")]
[Capability("INV-07"), Capability("INV-08"), Capability("INV-09"), Capability("INV-10")]
[Capability("FIN-10"), Capability("FIN-11"), Capability("FIN-12")]
[Capability("AR-05"), Capability("AR-06"), Capability("AR-07"), Capability("AP-06"), Capability("AP-07")]
[Capability("CAS-06"), Capability("CAS-07"), Capability("AST-05")]
[Capability("INT-02"), Capability("INT-03"), Capability("INT-04"), Capability("INT-05")]
[Capability("BIA-03"), Capability("BIA-04"), Capability("OPS-05")]
[Capability("EXT-01"), Capability("EXT-02"), Capability("EXT-05"), Capability("UXD-06"), Capability("UXD-07")]
[Capability("CFG-04"), Capability("CFG-05"), Capability("CFG-06"), Capability("CFG-09"), Capability("CFG-10"), Capability("CFG-12"), Capability("WEB-07")]
public static class MidMarketPermissions
{
    public static readonly PermissionKey ConfigOverrideManage = new("ext.config_override.manage");
    public static readonly PermissionKey CustomFieldManage = new("ext.custom_field.manage");
    public static readonly PermissionKey FeatureFlagManage = new("ext.feature_flag.manage");
    public static readonly PermissionKey WebhookManage = new("ext.webhook.manage");
    public static readonly PermissionKey OcrDraftVerify = new("ext.ocr_draft.verify");
    public static readonly PermissionKey SavedViewManage = new("ext.saved_view.manage");
    public static readonly PermissionKey BlanketContractManage = new("comm.blanket_contract.manage");
    public static readonly PermissionKey BlanketContractApprove = new("comm.blanket_contract.approve");
    public static readonly PermissionKey LandedCostManage = new("comm.landed_cost.manage");
    public static readonly PermissionKey LotSerialManage = new("inv.lot_serial.manage");
    public static readonly PermissionKey CloseControlManage = new("fin.close_control.manage");
    public static readonly PermissionKey CloseControlApprove = new("fin.close_control.approve");
}

public sealed class MidMarketPermissionModule : IPermissionModule
{
    public string ModuleCode => "EXT";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(MidMarketPermissions.ConfigOverrideManage, "FND-07", "Manage group/company/site config overrides", false),
        new(MidMarketPermissions.CustomFieldManage, "EXT-01", "Manage custom field definitions and rules", false),
        new(MidMarketPermissions.FeatureFlagManage, "CFG-09", "Manage tenant feature flags and kill switches", true),
        new(MidMarketPermissions.WebhookManage, "INT-03", "Manage signed webhook endpoints", true),
        new(MidMarketPermissions.OcrDraftVerify, "DOC-05", "Verify OCR/assistant draft before posting", false),
        new(MidMarketPermissions.SavedViewManage, "UXD-07", "Manage saved and shared UI views", false),
        new(MidMarketPermissions.BlanketContractManage, "SAL-08", "Create and release sales/purchase blanket contracts", false),
        new(MidMarketPermissions.BlanketContractApprove, "PUR-08", "Approve sales/purchase blanket contracts", true),
        new(MidMarketPermissions.LandedCostManage, "PUR-09", "Manage RFQ bids and landed cost allocations", false),
        new(MidMarketPermissions.LotSerialManage, "INV-08", "Manage lot/serial/quarantine/consignment stock", false),
        new(MidMarketPermissions.CloseControlManage, "FIN-11", "Manage allocations, close checklists and payment proposals", false),
        new(MidMarketPermissions.CloseControlApprove, "AP-06", "Approve close checklists and payment proposals", true)
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record ConfigOverrideDto(Guid Id, string ScopeLevel, Guid ScopeRefId, string ConfigKey, string ValueJson, int SourceVersion, DateOnly EffectiveFrom, string Status, long Version);
public sealed record CustomFieldDefDto(Guid Id, string EntityType, string StableFieldId, string DataType, bool IsIndexed, bool IsPii, bool IsRequired, string? RuleExpression, string Status, long Version);
public sealed record FeatureFlagDto(Guid Id, string FlagKey, int RolloutPercent, bool KillSwitch, string CohortSeed, long CacheVersion, long Version);
public sealed record WebhookEndpointDto(Guid Id, string EndpointCode, string TargetUrl, string EventTopics, string SigningSecretRef, int ReplayWindowSeconds, string Status, long Version);
public sealed record OcrDraftDto(Guid Id, Guid SourceDocumentId, string DocumentKind, string ExtractedAmount, string ExtractedTax, string CurrencyCode, string ProvenanceHash, string Status, Guid? VerifiedBy, Guid CreatedBy, long Version);
public sealed record BlanketContractDto(Guid Id, string ContractNo, string Direction, Guid PartyId, string CurrencyCode, string CommittedAmount, string ReleasedAmount, DateOnly ValidFrom, DateOnly ValidTo, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record LotSerialControlDto(Guid Id, Guid ItemId, string LotOrSerialNo, string TrackingKind, string OwnershipType, string QualityStatus, string StandardCost, DateOnly? ExpiryDate, long Version);
public sealed record CloseAllocationControlDto(Guid Id, string RecordKind, string Code, string PeriodYm, string SourceAmount, string AllocatedAmount, string Status, Guid OwnerUserId, Guid? ApprovedBy, long Version);
