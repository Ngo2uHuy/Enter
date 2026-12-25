using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.VerpExtendedSuite.Contracts;

[Capability("MFG-01"), Capability("MFG-02"), Capability("MFG-05")]
[Capability("QMS-01"), Capability("QMS-02"), Capability("QMS-03"), Capability("QMS-04")]
[Capability("PUR-01"), Capability("SAL-03"), Capability("SAL-06")]
[Capability("FIN-10"), Capability("CST-04"), Capability("TAX-03"), Capability("CFG-01"), Capability("BIA-01"), Capability("INT-01")]
public static class VerpExtendedPermissions
{
    public static readonly PermissionKey MfgWorkStepManage = new("mfg.work_step.manage");
    public static readonly PermissionKey MfgPlanManage = new("mfg.plan.manage");
    public static readonly PermissionKey MfgOutsourceManage = new("mfg.outsource.manage");
    public static readonly PermissionKey QmsStandardManage = new("qms.standard.manage");
    public static readonly PermissionKey QmsAqlManage = new("qms.aql.manage");
    public static readonly PermissionKey QmsCapaManage = new("qms.capa.manage");
    public static readonly PermissionKey QmsComplaintManage = new("qms.complaint.manage");
    public static readonly PermissionKey PurSuggestManage = new("pur.suggest.manage");
    public static readonly PermissionKey SalPriceTierManage = new("sal.price_tier.manage");
    public static readonly PermissionKey SalCompletionManage = new("sal.completion.manage");
    public static readonly PermissionKey FinOrderPnlManage = new("fin.order_pnl.manage");
    public static readonly PermissionKey FinOverheadManage = new("fin.overhead.manage");
    public static readonly PermissionKey TaxProviderManage = new("tax.provider_config.manage");
    public static readonly PermissionKey CfgGencodeCalendarManage = new("cfg.gencode_calendar.manage");
    public static readonly PermissionKey BiaSavedReportManage = new("bia.saved_report.manage");
    public static readonly PermissionKey IntImportMappingManage = new("int.import_mapping.manage");
}

public sealed class VerpExtendedPermissionModule : IPermissionModule
{
    public string ModuleCode => "MFG";
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(VerpExtendedPermissions.MfgWorkStepManage, "MFG-01", "Manage manufacturing work steps, molds, and target productivity", false),
        new(VerpExtendedPermissions.MfgPlanManage, "MFG-02", "Manage production plans, assignments, and labor logs", false),
        new(VerpExtendedPermissions.MfgOutsourceManage, "MFG-05", "Manage manufacturing outsource part/step requests", true),
        new(VerpExtendedPermissions.QmsStandardManage, "QMS-01", "Manage quality standards and defect error catalog", false),
        new(VerpExtendedPermissions.QmsAqlManage, "QMS-02", "Manage ISO 2859-1 AQL sampling rules", false),
        new(VerpExtendedPermissions.QmsCapaManage, "QMS-03", "Manage CAPA corrective actions and SoD closure", true),
        new(VerpExtendedPermissions.QmsComplaintManage, "QMS-04", "Manage customer quality complaints", false),
        new(VerpExtendedPermissions.PurSuggestManage, "PUR-01", "Manage purchase suggestions and outsource POs", true),
        new(VerpExtendedPermissions.SalPriceTierManage, "SAL-03", "Manage tiered pricing and discount rules", false),
        new(VerpExtendedPermissions.SalCompletionManage, "SAL-06", "Manage sales order completion acceptance vouchers", true),
        new(VerpExtendedPermissions.FinOrderPnlManage, "FIN-10", "Calculate and close per-order P&L for F3P sales payroll", true),
        new(VerpExtendedPermissions.FinOverheadManage, "CST-04", "Allocate manufacturing and period overhead costs", true),
        new(VerpExtendedPermissions.TaxProviderManage, "TAX-03", "Configure e-invoice providers via Vault secret refs", true),
        new(VerpExtendedPermissions.CfgGencodeCalendarManage, "CFG-01", "Configure auto-numbering gencode rules and work calendars", false),
        new(VerpExtendedPermissions.BiaSavedReportManage, "BIA-01", "Capture and view immutable period report snapshots", false),
        new(VerpExtendedPermissions.IntImportMappingManage, "INT-01", "Manage external data import column mapping profiles", false),
    ];
    public IEnumerable<SodRule> SodRules => [];
}

public sealed record WorkStepDto(Guid Id, string StepCode, string StepName, string? MoldCode, string TargetQtyPerHour, long Version);
public sealed record ProductionPlanDto(Guid Id, string PlanNo, string PeriodYm, string ItemCode, string PlannedQty, string ShiftCode, string Status, long Version);
public sealed record ProductionAssignmentDto(Guid Id, string AssignNo, string ProductionOrderNo, string StepCode, string WorkCenterCode, string AssignedQty, string CompletedQty, string Status, long Version);
public sealed record OutsourceRequestDto(Guid Id, string OutsourceNo, string OutsourceKind, string ProductionOrderNo, string VendorCode, string ItemOrStepCode, string Qty, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record LaborLogDto(Guid Id, string ProductionOrderNo, string StepCode, string EmployeeCode, DateOnly WorkDate, string HoursWorked, string GoodQty);
public sealed record QualityStandardDto(Guid Id, string StandardCode, string StandardName, string ErrorCode, string Severity, string ToleranceSpec);
public sealed record AqlRuleDto(Guid Id, string RuleCode, int LotMin, int LotMax, string InspectionLevel, string AqlLevel, int SampleSize, int AcceptNum, int RejectNum);
public sealed record CapaActionDto(Guid Id, string CapaNo, string SourceBatchNo, string Disposition, string RootCause, string CorrectivePlan, DateOnly DueDate, string Status, Guid CreatedBy, Guid? VerifiedBy, long Version);
public sealed record CustomerComplaintDto(Guid Id, string ComplaintNo, string CustomerCode, string SalesOrderRef, string DefectSummary, string? LinkedCapaNo, string Status);
public sealed record PurchaseSuggestionDto(Guid Id, string SuggestNo, string SourceRef, string ItemCode, string SuggestedQty, string? BestVendorCode, string? BestUnitPrice, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record OutsourcePoDto(Guid Id, string PoNo, string OutsourceReqNo, string VendorCode, string ServiceFeeVnd, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);
public sealed record PriceTierRuleDto(Guid Id, string RuleCode, string ItemCode, string MinQty, string UnitPrice, string DiscountPct, string NetUnitPrice);
public sealed record OrderCompletionVoucherDto(Guid Id, string VoucherNo, string SalesOrderNo, string CustomerCode, string AcceptedAmountVnd, DateOnly CompletionDate, string Status, Guid CreatedBy, Guid? ConfirmedBy, long Version);
public sealed record OrderPnlDto(Guid Id, string PnlNo, string PeriodYm, string SalesOrderNo, string RevenueVnd, string CogsVnd, string DirectExpenseVnd, string NetProfitVnd, bool PnlClosed, Guid CreatedBy, Guid? ClosedBy, long Version);
public sealed record OverheadAllocationDto(Guid Id, string AllocNo, string PeriodYm, string Basis, string PoolAmountVnd, string TargetCostCenter, string AllocatedAmountVnd, string Status);
public sealed record EinvoiceProviderConfigDto(Guid Id, string ProviderCode, string EndpointUrl, string VaultSecretRef, string InvoiceSeries, bool IsActive);
public sealed record GencodeRuleDto(Guid Id, string ObjectType, string Prefix, string DateFormat, int SeqDigits, long NextSeq);
public sealed record WorkCalendarDto(Guid Id, DateOnly HolidayDate, string HolidayName, bool IsPaidHoliday);
public sealed record SavedReportSnapshotDto(Guid Id, string SnapshotNo, string ReportCode, string PeriodYm, string ChecksumSha256, DateTimeOffset CreatedAt);
public sealed record ImportMappingProfileDto(Guid Id, string ProfileCode, string TargetEntity, string SourceFormat, string ColumnMapJson);
