using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpGapClosure.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.VerpGapClosure.Application;

public interface IVerpGapClosureStore
{
    Task<IReadOnlyList<ProductionMoldDto>> ListMoldsAsync(CancellationToken ct);
    Task InsertMoldAsync(ProductionMoldDto d, decimal cycleSec, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<ProductSemiDto>> ListSemisAsync(CancellationToken ct);
    Task InsertSemiAsync(ProductSemiDto d, decimal lossPct, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<MonthPlanDto>> ListMonthPlansAsync(CancellationToken ct);
    Task InsertMonthPlanAsync(MonthPlanDto d, decimal targetQty, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<ProductionTurnShiftDto>> ListTurnShiftsAsync(CancellationToken ct);
    Task InsertTurnShiftAsync(ProductionTurnShiftDto d, decimal plannedQty, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<OutsourceTrackDto>> ListOutsourceTracksAsync(CancellationToken ct);
    Task InsertOutsourceTrackAsync(OutsourceTrackDto d, decimal issued, decimal received, decimal scrap, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<ProductPurityCalcDto>> ListPurityCalcsAsync(CancellationToken ct);
    Task InsertPurityCalcAsync(ProductPurityCalcDto d, decimal raw, decimal std, decimal act, decimal adj, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<ProductPropertyDto>> ListPropertiesAsync(CancellationToken ct);
    Task InsertPropertyAsync(ProductPropertyDto d, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<InventoryRotationDto>> ListRotationsAsync(CancellationToken ct);
    Task InsertRotationAsync(InventoryRotationDto d, decimal avgInv, decimal cogs, decimal ratio, decimal doh, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<MaterialCalcRunDto>> ListMaterialCalcsAsync(CancellationToken ct);
    Task InsertMaterialCalcAsync(MaterialCalcRunDto d, decimal gross, decimal onHand, decimal onOrder, decimal netBuy, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<SupplierPriceListDto>> ListSupplierPricesAsync(CancellationToken ct);
    Task InsertSupplierPriceAsync(SupplierPriceListDto d, decimal minQty, decimal price, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<TimekeepingSymbolDto>> ListSymbolsAsync(CancellationToken ct);
    Task InsertSymbolAsync(TimekeepingSymbolDto d, decimal factor, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<DepartmentCalendarDto>> ListDeptCalendarsAsync(CancellationToken ct);
    Task InsertDeptCalendarAsync(DepartmentCalendarDto d, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<BarcodeConfigDto>> ListBarcodeConfigsAsync(CancellationToken ct);
    Task InsertBarcodeConfigAsync(BarcodeConfigDto d, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<UserNotificationDto>> ListNotificationsAsync(CancellationToken ct);
    Task InsertNotificationAsync(UserNotificationDto d, Guid actor, CancellationToken ct);
    Task<UserNotificationDto?> MarkNotificationReadAsync(Guid id, long expectedVersion, CancellationToken ct);
    Task<IReadOnlyList<UserGuideDto>> ListGuidesAsync(CancellationToken ct);
    Task InsertGuideAsync(UserGuideDto d, Guid actor, CancellationToken ct);
}

[Capability("MFG-04"), Capability("INV-07"), Capability("PUR-03"), Capability("HRM-04"), Capability("CFG-01"), Capability("DOC-04")]
public sealed class VerpGapClosureService(
    ITransactionRunner tx,
    IVerpGapClosureStore store,
    IPermissionService perms,
    IExecutionScopeAccessor scopes,
    IIdGenerator ids,
    IdempotencyCompletion idempotency,
    IClock clock)
{
    private Task<IReadOnlyList<T>> Q<T>(PermissionKey perm, Func<CancellationToken, Task<IReadOnlyList<T>>> fn, CancellationToken ct0)
        => tx.ReadAsync(async ct =>
        {
            await perms.RequireAsync(perm, ct).ConfigureAwait(false);
            return await fn(ct).ConfigureAwait(false);
        }, ct0);

    public Task<IReadOnlyList<ProductionMoldDto>> ListMoldsAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.MfgMoldSemi, store.ListMoldsAsync, ct);

    public Task<ProductionMoldDto> CreateMoldAsync(string moldCode, string moldName, string workStepCode, int cavityCount, string cycleTimeSeconds, int shotCount, int maxShotCount, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.MfgMoldSemi, ct).ConfigureAwait(false);
            var cycle = ParseDec(cycleTimeSeconds, "cycleTimeSeconds");
            if (cavityCount < 1 || maxShotCount < 1 || shotCount < 0)
                throw new ErpException(PlatformErrors.InvalidField("cavityCount", "mfg.mold.invalid", "Thông số khuôn mẫu không hợp lệ."));
            var status = shotCount >= maxShotCount ? "maintenance" : "active";
            var dto = new ProductionMoldDto(ids.NewId(), moldCode.Trim(), moldName.Trim(), workStepCode.Trim(), cavityCount, DecimalText.Format(cycle), shotCount, maxShotCount, status, 1);
            await store.InsertMoldAsync(dto, cycle, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mfg.mold", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<ProductSemiDto>> ListSemisAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.MfgMoldSemi, store.ListSemisAsync, ct);

    public Task<ProductSemiDto> CreateSemiAsync(string semiCode, string semiName, string parentItemCode, string workStepCode, string lossRatePct, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.MfgMoldSemi, ct).ConfigureAwait(false);
            var loss = ParseDec(lossRatePct, "lossRatePct");
            if (loss < 0m || loss >= 100m)
                throw new ErpException(PlatformErrors.InvalidField("lossRatePct", "mfg.semi.invalid_loss", "Tỷ lệ hao hụt phải từ 0 đến < 100%."));
            var dto = new ProductSemiDto(ids.NewId(), semiCode.Trim(), semiName.Trim(), parentItemCode.Trim(), workStepCode.Trim(), DecimalText.Format(loss), true, 1);
            await store.InsertSemiAsync(dto, loss, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mfg.semi", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<MonthPlanDto>> ListMonthPlansAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.MfgMonthPlanShift, store.ListMonthPlansAsync, ct);

    public Task<MonthPlanDto> CreateMonthPlanAsync(string planCode, string periodYm, string itemCode, string targetQty, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.MfgMonthPlanShift, ct).ConfigureAwait(false);
            var qty = ParseDec(targetQty, "targetQty");
            if (qty <= 0m) throw new ErpException(PlatformErrors.InvalidField("targetQty", "mfg.month_plan.invalid_qty", "Sản lượng mục tiêu phải > 0."));
            var dto = new MonthPlanDto(ids.NewId(), planCode.Trim(), periodYm.Trim(), itemCode.Trim(), DecimalText.Format(qty), "0", "draft", 1);
            await store.InsertMonthPlanAsync(dto, qty, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mfg.month_plan", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<ProductionTurnShiftDto>> ListTurnShiftsAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.MfgMonthPlanShift, store.ListTurnShiftsAsync, ct);

    public Task<ProductionTurnShiftDto> CreateTurnShiftAsync(DateOnly scheduleDate, string shiftCode, string lineCode, string workStepCode, string plannedQty, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.MfgMonthPlanShift, ct).ConfigureAwait(false);
            var qty = ParseDec(plannedQty, "plannedQty");
            if (qty <= 0m) throw new ErpException(PlatformErrors.InvalidField("plannedQty", "mfg.turn_shift.invalid_qty", "Số lượng phân ca phải > 0."));
            var dto = new ProductionTurnShiftDto(ids.NewId(), scheduleDate, shiftCode.Trim(), lineCode.Trim(), workStepCode.Trim(), DecimalText.Format(qty), 1);
            await store.InsertTurnShiftAsync(dto, qty, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mfg.turn_shift", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<OutsourceTrackDto>> ListOutsourceTracksAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.MfgOutsourceTrack, store.ListOutsourceTracksAsync, ct);

    public Task<OutsourceTrackDto> CreateOutsourceTrackAsync(string trackNo, string outsourceReqNo, string supplierCode, string itemCode, string issuedMaterialQty, string receivedOutputQty, string scrapQty, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.MfgOutsourceTrack, ct).ConfigureAwait(false);
            var issued = ParseDec(issuedMaterialQty, "issuedMaterialQty");
            var received = ParseDec(receivedOutputQty, "receivedOutputQty");
            var scrap = ParseDec(scrapQty, "scrapQty");
            var status = received + scrap >= issued && issued > 0m ? "reconciled" : "in_progress";
            var dto = new OutsourceTrackDto(ids.NewId(), trackNo.Trim(), outsourceReqNo.Trim(), supplierCode.Trim(), itemCode.Trim(), DecimalText.Format(issued), DecimalText.Format(received), DecimalText.Format(scrap), status, 1);
            await store.InsertOutsourceTrackAsync(dto, issued, received, scrap, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mfg.outsource_track", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<ProductPurityCalcDto>> ListPurityCalcsAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.InvPurityRotation, store.ListPurityCalcsAsync, ct);

    public Task<ProductPurityCalcDto> CreatePurityCalcAsync(string calcNo, string itemCode, string lotNo, string rawQty, string standardPurityPct, string actualPurityPct, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.InvPurityRotation, ct).ConfigureAwait(false);
            var raw = ParseDec(rawQty, "rawQty");
            var std = ParseDec(standardPurityPct, "standardPurityPct");
            var act = ParseDec(actualPurityPct, "actualPurityPct");
            if (raw <= 0m || std <= 0m || std > 100m || act <= 0m || act > 100m)
                throw new ErpException(PlatformErrors.InvalidField("actualPurityPct", "inv.purity.invalid", "Hàm lượng chuẩn/thực tế phải trong khoảng (0, 100] và SL > 0."));
            var adj = RoundingPolicy.Default.Round(raw * (act / std), 4);
            var dto = new ProductPurityCalcDto(ids.NewId(), calcNo.Trim(), itemCode.Trim(), lotNo.Trim(), DecimalText.Format(raw), DecimalText.Format(std), DecimalText.Format(act), DecimalText.Format(adj), 1);
            await store.InsertPurityCalcAsync(dto, raw, std, act, adj, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.purity_calc", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<ProductPropertyDto>> ListPropertiesAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.InvPurityRotation, store.ListPropertiesAsync, ct);

    public Task<ProductPropertyDto> CreatePropertyAsync(string propertyCode, string propertyName, string dataType, string? unitLabel, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.InvPurityRotation, ct).ConfigureAwait(false);
            var dto = new ProductPropertyDto(ids.NewId(), propertyCode.Trim(), propertyName.Trim(), dataType.Trim(), string.IsNullOrWhiteSpace(unitLabel) ? null : unitLabel.Trim(), true, 1);
            await store.InsertPropertyAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.property", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<InventoryRotationDto>> ListRotationsAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.InvPurityRotation, store.ListRotationsAsync, ct);

    public Task<InventoryRotationDto> ComputeRotationAsync(string periodYm, string warehouseCode, string itemCode, string avgInventoryValue, string cogsPeriodValue, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.InvPurityRotation, ct).ConfigureAwait(false);
            var avgInv = ParseDec(avgInventoryValue, "avgInventoryValue");
            var cogs = ParseDec(cogsPeriodValue, "cogsPeriodValue");
            var ratio = avgInv > 0m ? RoundingPolicy.Default.Round(cogs / avgInv, 4) : 0m;
            var doh = ratio > 0m ? RoundingPolicy.Default.Round(30m / ratio, 2) : 0m;
            var dto = new InventoryRotationDto(ids.NewId(), periodYm.Trim(), warehouseCode.Trim(), itemCode.Trim(), DecimalText.Format(avgInv), DecimalText.Format(cogs), DecimalText.Format(ratio), DecimalText.Format(doh), 1);
            await store.InsertRotationAsync(dto, avgInv, cogs, ratio, doh, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.rotation", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<MaterialCalcRunDto>> ListMaterialCalcsAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.PurMaterialCalcPricing, store.ListMaterialCalcsAsync, ct);

    public Task<MaterialCalcRunDto> CreateMaterialCalcAsync(string calcNo, string periodYm, string itemCode, string grossRequiredQty, string onHandQty, string onOrderQty, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.PurMaterialCalcPricing, ct).ConfigureAwait(false);
            var gross = ParseDec(grossRequiredQty, "grossRequiredQty");
            var onHand = ParseDec(onHandQty, "onHandQty");
            var onOrder = ParseDec(onOrderQty, "onOrderQty");
            var net = gross - onHand - onOrder;
            var netBuy = net > 0m ? RoundingPolicy.Default.Round(net, 4) : 0m;
            var dto = new MaterialCalcRunDto(ids.NewId(), calcNo.Trim(), periodYm.Trim(), itemCode.Trim(), DecimalText.Format(gross), DecimalText.Format(onHand), DecimalText.Format(onOrder), DecimalText.Format(netBuy), 1);
            await store.InsertMaterialCalcAsync(dto, gross, onHand, onOrder, netBuy, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "pur.material_calc", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<SupplierPriceListDto>> ListSupplierPricesAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.PurMaterialCalcPricing, store.ListSupplierPricesAsync, ct);

    public Task<SupplierPriceListDto> CreateSupplierPriceAsync(string supplierCode, string itemCode, string uomCode, string minQty, string unitPrice, string currencyCode, DateOnly validFrom, DateOnly? validTo, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.PurMaterialCalcPricing, ct).ConfigureAwait(false);
            var mq = ParseDec(minQty, "minQty");
            var up = ParseDec(unitPrice, "unitPrice");
            var dto = new SupplierPriceListDto(ids.NewId(), supplierCode.Trim(), itemCode.Trim(), uomCode.Trim(), DecimalText.Format(mq), DecimalText.Format(up), currencyCode.Trim().ToUpperInvariant(), validFrom, validTo, true, 1);
            await store.InsertSupplierPriceAsync(dto, mq, up, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "pur.supplier_price", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<TimekeepingSymbolDto>> ListSymbolsAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.HrmSymbolCalendar, store.ListSymbolsAsync, ct);

    public Task<TimekeepingSymbolDto> CreateSymbolAsync(string symbolCode, string symbolName, string symbolKind, string workUnitFactor, bool isPaid, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.HrmSymbolCalendar, ct).ConfigureAwait(false);
            var factor = ParseDec(workUnitFactor, "workUnitFactor");
            var dto = new TimekeepingSymbolDto(ids.NewId(), symbolCode.Trim().ToUpperInvariant(), symbolName.Trim(), symbolKind.Trim(), DecimalText.Format(factor), isPaid, 1);
            await store.InsertSymbolAsync(dto, factor, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.symbol", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<DepartmentCalendarDto>> ListDeptCalendarsAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.HrmSymbolCalendar, store.ListDeptCalendarsAsync, ct);

    public Task<DepartmentCalendarDto> CreateDeptCalendarAsync(string departmentCode, DateOnly calendarDate, string dayKind, string? shiftCode, string? note, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.HrmSymbolCalendar, ct).ConfigureAwait(false);
            var dto = new DepartmentCalendarDto(ids.NewId(), departmentCode.Trim(), calendarDate, dayKind.Trim(), string.IsNullOrWhiteSpace(shiftCode) ? null : shiftCode.Trim(), string.IsNullOrWhiteSpace(note) ? null : note.Trim(), 1);
            await store.InsertDeptCalendarAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.dept_calendar", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<BarcodeConfigDto>> ListBarcodeConfigsAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.CfgBarcodeNotify, store.ListBarcodeConfigsAsync, ct);

    public Task<BarcodeConfigDto> CreateBarcodeConfigAsync(string configCode, string standardKind, string prefix, string patternTemplate, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.CfgBarcodeNotify, ct).ConfigureAwait(false);
            var dto = new BarcodeConfigDto(ids.NewId(), configCode.Trim(), standardKind.Trim(), prefix?.Trim() ?? string.Empty, patternTemplate.Trim(), true, 1);
            await store.InsertBarcodeConfigAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cfg.barcode", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<UserNotificationDto>> ListNotificationsAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.CfgBarcodeNotify, store.ListNotificationsAsync, ct);

    public Task<UserNotificationDto> CreateNotificationAsync(string title, string body, string severity, string? refRoute, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.CfgBarcodeNotify, ct).ConfigureAwait(false);
            var dto = new UserNotificationDto(ids.NewId(), title.Trim(), body.Trim(), severity.Trim(), string.IsNullOrWhiteSpace(refRoute) ? null : refRoute.Trim(), false, clock.UtcNow, 1);
            await store.InsertNotificationAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cfg.notification", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<UserNotificationDto> MarkNotificationReadAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.CfgBarcodeNotify, ct).ConfigureAwait(false);
            var updated = await store.MarkNotificationReadAsync(id, expectedVersion, ct).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.NotFound("notification"));
            await idempotency.CompleteAsync(new(200, "cfg.notification", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, ct0);

    public Task<IReadOnlyList<UserGuideDto>> ListGuidesAsync(CancellationToken ct) => Q(VerpGapClosurePermissions.CfgGuide, store.ListGuidesAsync, ct);

    public Task<UserGuideDto> CreateGuideAsync(string guideCode, string moduleCode, string title, string contentMd, CancellationToken ct0)
        => tx.ExecuteAsync(async ct =>
        {
            await perms.RequireAsync(VerpGapClosurePermissions.CfgGuide, ct).ConfigureAwait(false);
            var dto = new UserGuideDto(ids.NewId(), guideCode.Trim(), moduleCode.Trim().ToUpperInvariant(), title.Trim(), contentMd.Trim(), true, 1);
            await store.InsertGuideAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cfg.guide", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    private static decimal ParseDec(string raw, string field)
        => DecimalText.TryParse(raw, 8, 20, out var v)
            ? v
            : throw new ErpException(PlatformErrors.InvalidField(field, "verp_gap.invalid_decimal", $"Giá trị thập phân không hợp lệ ở trường '{field}'."));
}
