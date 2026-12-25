using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.VerpGapClosure.Contracts;

[Capability("MFG-04"), Capability("INV-07"), Capability("PUR-03"), Capability("HRM-04"), Capability("CFG-01"), Capability("DOC-04")]
public static class VerpGapClosurePermissions
{
    public static readonly PermissionKey MfgMoldSemi = new("mfg.mold_semi.manage");
    public static readonly PermissionKey MfgMonthPlanShift = new("mfg.month_plan_shift.manage");
    public static readonly PermissionKey MfgOutsourceTrack = new("mfg.outsource_track.manage");
    public static readonly PermissionKey InvPurityRotation = new("inv.purity_rotation.manage");
    public static readonly PermissionKey PurMaterialCalcPricing = new("pur.material_calc_pricing.manage");
    public static readonly PermissionKey HrmSymbolCalendar = new("hrm.timekeeping_symbol_cal.manage");
    public static readonly PermissionKey CfgBarcodeNotify = new("cfg.barcode_notify.manage");
    public static readonly PermissionKey CfgGuide = new("cfg.guide.manage");
}

public sealed class VerpGapClosurePermissionModule : IPermissionModule
{
    public string ModuleCode => "VERP";

    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(VerpGapClosurePermissions.MfgMoldSemi, "MFG-04", "Quản lý khuôn mẫu sản xuất và bán thành phẩm theo công đoạn", false),
        new(VerpGapClosurePermissions.MfgMonthPlanShift, "MFG-04", "Quản lý kế hoạch sản xuất tháng và lịch xoay ca sản xuất", false),
        new(VerpGapClosurePermissions.MfgOutsourceTrack, "MFG-04", "Theo dõi tiến độ xuất vật tư và nhận thành phẩm gia công ngoài", false),
        new(VerpGapClosurePermissions.InvPurityRotation, "INV-07", "Quản lý tính hàm lượng/độ tinh khiết, thuộc tính hàng hóa và vòng quay tồn kho", false),
        new(VerpGapClosurePermissions.PurMaterialCalcPricing, "PUR-03", "Tính nhu cầu mua vật tư (MRP) và quản lý bảng giá nhà cung cấp", false),
        new(VerpGapClosurePermissions.HrmSymbolCalendar, "HRM-04", "Quản lý ký hiệu chấm công/nghỉ phép và lịch làm việc phòng ban", false),
        new(VerpGapClosurePermissions.CfgBarcodeNotify, "CFG-01", "Quản lý cấu hình mã vạch/QR và trung tâm thông báo nội bộ", false),
        new(VerpGapClosurePermissions.CfgGuide, "DOC-04", "Quản lý kho hướng dẫn sử dụng / SOP nội bộ", false),
    ];

    public IEnumerable<SodRule> SodRules => [];
}

public sealed record ProductionMoldDto(Guid Id, string MoldCode, string MoldName, string WorkStepCode, int CavityCount, string CycleTimeSeconds, int ShotCount, int MaxShotCount, string Status, long Version);
public sealed record ProductSemiDto(Guid Id, string SemiCode, string SemiName, string ParentItemCode, string WorkStepCode, string LossRatePct, bool IsActive, long Version);
public sealed record MonthPlanDto(Guid Id, string PlanCode, string PeriodYm, string ItemCode, string TargetQty, string CompletedQty, string Status, long Version);
public sealed record ProductionTurnShiftDto(Guid Id, DateOnly ScheduleDate, string ShiftCode, string LineCode, string WorkStepCode, string PlannedQty, long Version);
public sealed record OutsourceTrackDto(Guid Id, string TrackNo, string OutsourceReqNo, string SupplierCode, string ItemCode, string IssuedMaterialQty, string ReceivedOutputQty, string ScrapQty, string Status, long Version);
public sealed record ProductPurityCalcDto(Guid Id, string CalcNo, string ItemCode, string LotNo, string RawQty, string StandardPurityPct, string ActualPurityPct, string AdjustedQty, long Version);
public sealed record ProductPropertyDto(Guid Id, string PropertyCode, string PropertyName, string DataType, string? UnitLabel, bool IsActive, long Version);
public sealed record InventoryRotationDto(Guid Id, string PeriodYm, string WarehouseCode, string ItemCode, string AvgInventoryValue, string CogsPeriodValue, string TurnoverRatio, string DaysOnHand, long Version);
public sealed record MaterialCalcRunDto(Guid Id, string CalcNo, string PeriodYm, string ItemCode, string GrossRequiredQty, string OnHandQty, string OnOrderQty, string NetPurchaseQty, long Version);
public sealed record SupplierPriceListDto(Guid Id, string SupplierCode, string ItemCode, string UomCode, string MinQty, string UnitPrice, string CurrencyCode, DateOnly ValidFrom, DateOnly? ValidTo, bool IsActive, long Version);
public sealed record TimekeepingSymbolDto(Guid Id, string SymbolCode, string SymbolName, string SymbolKind, string WorkUnitFactor, bool IsPaid, long Version);
public sealed record DepartmentCalendarDto(Guid Id, string DepartmentCode, DateOnly CalendarDate, string DayKind, string? ShiftCode, string? Note, long Version);
public sealed record BarcodeConfigDto(Guid Id, string ConfigCode, string StandardKind, string Prefix, string PatternTemplate, bool IsActive, long Version);
public sealed record UserNotificationDto(Guid Id, string Title, string Body, string Severity, string? RefRoute, bool IsRead, DateTimeOffset CreatedAt, long Version);
public sealed record UserGuideDto(Guid Id, string GuideCode, string ModuleCode, string Title, string ContentMd, bool IsPublished, long Version);
