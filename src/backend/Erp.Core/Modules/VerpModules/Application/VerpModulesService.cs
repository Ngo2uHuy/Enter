using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Paging;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpModules.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.VerpModules.Application;

public interface IVerpModulesStore
{
    Task<PagedResult<PoAssignmentDto>> ListPoAssignmentsAsync(PageRequest page, CancellationToken ct);
    Task<PoAssignmentDto?> GetPoAssignmentAsync(Guid id, CancellationToken ct);
    Task InsertPoAssignmentAsync(PoAssignmentDto dto, decimal qp, decimal df, decimal ofee, decimal tax, decimal tot, CancellationToken ct);
    Task UpdatePoAssignmentAsync(PoAssignmentDto dto, CancellationToken ct);

    Task<PagedResult<StockPackageDto>> ListPackagesAsync(PageRequest page, CancellationToken ct);
    Task<StockPackageDto?> GetPackageAsync(Guid id, CancellationToken ct);
    Task InsertPackageAsync(StockPackageDto dto, decimal pri, decimal sec, Guid createdBy, CancellationToken ct);
    Task UpdatePackageStatusAsync(Guid id, string status, long version, CancellationToken ct);

    Task<PagedResult<ProductionHandoverDto>> ListHandoversAsync(PageRequest page, CancellationToken ct);
    Task<ProductionHandoverDto?> GetHandoverAsync(Guid id, CancellationToken ct);
    Task InsertHandoverAsync(ProductionHandoverDto dto, decimal qty, CancellationToken ct);
    Task UpdateHandoverAsync(ProductionHandoverDto dto, decimal acceptedQty, CancellationToken ct);

    Task<PagedResult<ProductCostCalcDto>> ListCostCalcsAsync(PageRequest page, CancellationToken ct);
    Task<ProductCostCalcDto?> GetCostCalcAsync(Guid id, CancellationToken ct);
    Task InsertCostCalcAsync(ProductCostCalcDto dto, decimal outQty, decimal mat, decimal lab, decimal ovh, decimal tot, decimal unit, CancellationToken ct);
    Task UpdateCostCalcAsync(ProductCostCalcDto dto, CancellationToken ct);

    Task<PagedResult<InvoiceClearingDto>> ListClearingsAsync(PageRequest page, CancellationToken ct);
    Task<InvoiceClearingDto?> GetClearingAsync(Guid id, CancellationToken ct);
    Task InsertClearingAsync(InvoiceClearingDto dto, decimal amt, CancellationToken ct);
    Task UpdateClearingAsync(InvoiceClearingDto dto, CancellationToken ct);

    Task<PagedResult<AttendanceSummaryDto>> ListAttendanceAsync(string? periodYm, PageRequest page, CancellationToken ct);
    Task<AttendanceSummaryDto?> GetAttendanceAsync(Guid id, CancellationToken ct);
    Task InsertAttendanceAsync(AttendanceSummaryDto dto, decimal std, decimal act, decimal ot, decimal pl, decimal ul, decimal sl, CancellationToken ct);
    Task UpdateAttendanceAsync(AttendanceSummaryDto dto, CancellationToken ct);

    Task<PagedResult<Payroll3PSheetDto>> ListF3PAsync(string? periodYm, PageRequest page, CancellationToken ct);
    Task<Payroll3PSheetDto?> GetF3PAsync(Guid id, CancellationToken ct);
    Task InsertF3PAsync(Payroll3PSheetDto dto, decimal p1, decimal p2, decimal p3, decimal tot, CancellationToken ct);
    Task UpdateF3PAsync(Payroll3PSheetDto dto, CancellationToken ct);
}

/// <summary>Công thức thuần nghiệp vụ VErp cho 6 phân hệ: PUR, Stock Package, MFG Handover, Costing/Clearing, HRM Attendance, Payroll 3P.</summary>
public static class VerpModuleMath
{
    /// <summary>F3P Group A (Sản xuất): hệ số cá nhân = chuyên môn (<=0.5) + chuyên cần (<=0.2) + thái độ (<=0.3), phân bổ từ pool LSX.</summary>
    public static (decimal Factor, decimal P3Amount) ComputeF3PProduction(decimal skill, decimal attendance, decimal attitude, decimal teamPoolAmount, decimal totalTeamFactor)
    {
        if (skill is < 0m or > 0.5m) throw new ErpException(PlatformErrors.InvalidField("skill", "pay.f3p.invalid_factor", "Skill factor must be 0..0.5."));
        if (attendance is < 0m or > 0.2m) throw new ErpException(PlatformErrors.InvalidField("attendance", "pay.f3p.invalid_factor", "Attendance factor must be 0..0.2."));
        if (attitude is < 0m or > 0.3m) throw new ErpException(PlatformErrors.InvalidField("attitude", "pay.f3p.invalid_factor", "Attitude factor must be 0..0.3."));
        if (totalTeamFactor <= 0m) throw new ErpException(PlatformErrors.InvalidField("totalTeamFactor", "pay.f3p.invalid_pool", "Total team factor must be > 0."));
        var factor = skill + attendance + attitude;
        var share = RoundingPolicy.Divide(RoundingPolicy.Multiply(teamPoolAmount, factor, "p3"), totalTeamFactor, "p3");
        return (factor, RoundingPolicy.Default.Round(share, 0));
    }

    /// <summary>F3P Group B (Hoa hồng KD): chỉ tính cho đơn đã chốt lãi/lỗ; suy ra loại giá từ tỷ lệ giá bán thực tế/giá niêm yết.</summary>
    public static (string PriceTier, decimal P3Amount) ComputeF3PSalesCommission(bool pnlClosed, decimal actualRevenue, decimal listRevenue, decimal commissionRate)
    {
        if (!pnlClosed) throw new ErpException(new ErpError("pay.f3p.pnl_not_closed", ErrorKind.Conflict, "F3P Sales Commission requires closed order P&L."));
        if (listRevenue <= 0m) throw new ErpException(PlatformErrors.InvalidField("listRevenue", "pay.f3p.invalid_revenue", "List revenue must be > 0."));
        var ratio = RoundingPolicy.Divide(actualRevenue, listRevenue, "priceRatio");
        var tier = ratio >= 1.0m ? "tier_1_full" : ratio >= 0.9m ? "tier_2_discount" : "tier_3_floor";
        var p3 = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(actualRevenue, commissionRate, "commission"), 0);
        return (tier, p3);
    }

    /// <summary>F3P Group C (Gián tiếp): P3 = P3_base * clamp(%HS, 40%, 120%).</summary>
    public static (decimal ClampedPct, decimal P3Amount) ComputeF3PIndirect(decimal p3Base, decimal performancePct)
    {
        var clamped = Math.Clamp(performancePct, 40m, 120m);
        var ratio = RoundingPolicy.Divide(clamped, 100m, "perfRatio");
        var p3 = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(p3Base, ratio, "p3Indirect"), 0);
        return (clamped, p3);
    }
}

[Capability("PUR-01"), Capability("PUR-02"), Capability("PUR-03")]
[Capability("INV-02"), Capability("INV-05"), Capability("WMS-01"), Capability("WMS-05")]
[Capability("MFG-02"), Capability("MFG-05")]
[Capability("FIN-10"), Capability("CST-04"), Capability("AR-02"), Capability("AP-03")]
[Capability("HRM-04"), Capability("HRM-05"), Capability("HRM-06")]
[Capability("PAY-01"), Capability("PAY-02"), Capability("PAY-05")]
public sealed class VerpModulesService(
    ITransactionRunner transactions, IVerpModulesStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    // --- 1. PURCHASING: PO Assignment & 2-step Vendor Quote ---
    public Task<PagedResult<PoAssignmentDto>> ListPoAssignmentsAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpModulesPermissions.PoAssignmentManage, ct).ConfigureAwait(false); return await store.ListPoAssignmentsAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<PoAssignmentDto> CreatePoAssignmentAsync(string assignmentNo, string suggestRefNo, string supplierCode, Guid assigneeUserId, string currencyCode, string quotedPrice, string deliveryFee, string otherFee, string taxAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.PoAssignmentManage, ct).ConfigureAwait(false);
            var qp = NonNeg(quotedPrice, "quotedPrice"); var df = NonNeg(deliveryFee, "deliveryFee");
            var ofee = NonNeg(otherFee, "otherFee"); var tax = NonNeg(taxAmount, "taxAmount");
            var tot = qp + df + ofee + tax;
            var dto = new PoAssignmentDto(ids.NewId(), Text(assignmentNo, "assignmentNo", 64), Text(suggestRefNo, "suggestRefNo", 64), Text(supplierCode, "supplierCode", 64), assigneeUserId, Currency(currencyCode), DecimalText.Format(qp), DecimalText.Format(df), DecimalText.Format(ofee), DecimalText.Format(tax), DecimalText.Format(tot), false, "assigned", scopes.Current.RequiredUser.Value, null, null, 1);
            await store.InsertPoAssignmentAsync(dto, qp, df, ofee, tax, tot, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "pur.assignment", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<PoAssignmentDto> CheckOrApprovePoAssignmentAsync(Guid id, long expectedVersion, string step, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.PoAssignmentApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPoAssignmentAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("po assignment"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            PoAssignmentDto next;
            if (step == "check")
            {
                if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "PUR-02 creator cannot self-check vendor quote."));
                next = cur with { Status = "checked", CheckedBy = actor, IsConfirmed = true };
            }
            else if (step == "approve")
            {
                if (cur.Status != "checked") throw new ErpException(new ErpError("pur.assignment.not_checked", ErrorKind.Conflict, "Vendor quote must be checked before final approval."));
                if (cur.CreatedBy == actor || cur.CheckedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "PUR-03 final approver must differ from creator and checker."));
                next = cur with { Status = "approved", ApprovedBy = actor };
            }
            else throw Invalid("step", "check|approve.");
            await store.UpdatePoAssignmentAsync(next, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "pur.assignment", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    // --- 2. STOCK: Physical Packages (Create / Split / Merge) ---
    public Task<PagedResult<StockPackageDto>> ListPackagesAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpModulesPermissions.StockPackageManage, ct).ConfigureAwait(false); return await store.ListPackagesAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<StockPackageDto> CreatePackageAsync(string packageCode, string warehouseCode, string locationPathCode, string itemCode, string primaryQty, string secondaryQty, DateOnly? expiryDate, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.StockPackageManage, ct).ConfigureAwait(false);
            var pri = Pos(primaryQty, "primaryQty"); var sec = NonNeg(secondaryQty, "secondaryQty");
            var dto = new StockPackageDto(ids.NewId(), Text(packageCode, "packageCode", 64), Text(warehouseCode, "warehouseCode", 64), Text(locationPathCode, "locationPathCode", 64), Text(itemCode, "itemCode", 64), DecimalText.Format(pri), DecimalText.Format(sec), null, expiryDate, "active", 1);
            await store.InsertPackageAsync(dto, pri, sec, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.package", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<StockPackageDto>> SplitPackageAsync(Guid sourceId, long expectedVersion, string splitPrimaryQty, string childCodeA, string childCodeB, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.StockPackageManage, ct).ConfigureAwait(false);
            var src = await store.GetPackageAsync(sourceId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("stock package"));
            if (src.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (src.Status != "active") throw new ErpException(new ErpError("inv.package.not_active", ErrorKind.Conflict, "Only active package can be split."));
            var srcQty = Pos(src.PrimaryQty, "primaryQty");
            var qtyA = Pos(splitPrimaryQty, "splitPrimaryQty");
            if (qtyA >= srcQty) throw new ErpException(new ErpError("inv.package.invalid_split", ErrorKind.Validation, "Split quantity must be strictly less than source package quantity (INV-20)."));
            var qtyB = srcQty - qtyA;
            var actor = scopes.Current.RequiredUser.Value;
            await store.UpdatePackageStatusAsync(src.Id, "split", expectedVersion, ct).ConfigureAwait(false);
            var pA = new StockPackageDto(ids.NewId(), Text(childCodeA, "childCodeA", 64), src.WarehouseCode, src.LocationPathCode, src.ItemCode, DecimalText.Format(qtyA), "0", src.Id, src.ExpiryDate, "active", 1);
            var pB = new StockPackageDto(ids.NewId(), Text(childCodeB, "childCodeB", 64), src.WarehouseCode, src.LocationPathCode, src.ItemCode, DecimalText.Format(qtyB), "0", src.Id, src.ExpiryDate, "active", 1);
            await store.InsertPackageAsync(pA, qtyA, 0m, actor, ct).ConfigureAwait(false);
            await store.InsertPackageAsync(pB, qtyB, 0m, actor, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("inv.package.split", "inv.package", src.Id, "INV-02", $"{src.PackageCode}->{pA.PackageCode}+{pB.PackageCode}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "inv.package", src.Id, expectedVersion + 1, null, null, null, null), ct).ConfigureAwait(false);
            return (IReadOnlyList<StockPackageDto>)[pA, pB];
        }, ct0);

    public Task<StockPackageDto> MergePackagesAsync(Guid packageAId, long versionA, Guid packageBId, long versionB, string mergedCode, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.StockPackageManage, ct).ConfigureAwait(false);
            if (packageAId == packageBId) throw Invalid("packageBId", "Cannot merge package with itself.");
            var a = await store.GetPackageAsync(packageAId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("package A"));
            var b = await store.GetPackageAsync(packageBId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("package B"));
            if (a.Version != versionA || b.Version != versionB) throw new ErpException(PlatformErrors.VersionMismatch());
            if (a.Status != "active" || b.Status != "active") throw new ErpException(new ErpError("inv.package.not_active", ErrorKind.Conflict, "Both packages must be active to merge."));
            if (!string.Equals(a.ItemCode, b.ItemCode, StringComparison.OrdinalIgnoreCase) || !string.Equals(a.WarehouseCode, b.WarehouseCode, StringComparison.OrdinalIgnoreCase))
                throw new ErpException(new ErpError("inv.package.incompatible_merge", ErrorKind.Validation, "Merged packages must share item and warehouse."));
            var totalPri = Pos(a.PrimaryQty, "a") + Pos(b.PrimaryQty, "b");
            var totalSec = NonNeg(a.SecondaryQty, "sa") + NonNeg(b.SecondaryQty, "sb");
            await store.UpdatePackageStatusAsync(a.Id, "merged", versionA, ct).ConfigureAwait(false);
            await store.UpdatePackageStatusAsync(b.Id, "merged", versionB, ct).ConfigureAwait(false);
            var merged = new StockPackageDto(ids.NewId(), Text(mergedCode, "mergedCode", 64), a.WarehouseCode, a.LocationPathCode, a.ItemCode, DecimalText.Format(totalPri), DecimalText.Format(totalSec), a.Id, a.ExpiryDate ?? b.ExpiryDate, "active", 1);
            await store.InsertPackageAsync(merged, totalPri, totalSec, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.package", merged.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return merged;
        }, ct0);

    // --- 3. MANUFACTURING: Inter-Step Production Handover ---
    public Task<PagedResult<ProductionHandoverDto>> ListHandoversAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpModulesPermissions.HandoverManage, ct).ConfigureAwait(false); return await store.ListHandoversAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<ProductionHandoverDto> CreateHandoverAsync(string handoverNo, string productionOrderNo, string fromStepCode, string toStepCode, string itemCode, string handoverQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.HandoverManage, ct).ConfigureAwait(false);
            var fs = Text(fromStepCode, "fromStepCode", 64); var ts = Text(toStepCode, "toStepCode", 64);
            if (string.Equals(fs, ts, StringComparison.OrdinalIgnoreCase)) throw Invalid("toStepCode", "Destination step must differ from source step.");
            var qty = Pos(handoverQty, "handoverQty");
            var dto = new ProductionHandoverDto(ids.NewId(), Text(handoverNo, "handoverNo", 64), Text(productionOrderNo, "productionOrderNo", 64), fs, ts, Text(itemCode, "itemCode", 64), DecimalText.Format(qty), "0", "pending", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertHandoverAsync(dto, qty, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mfg.handover", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<ProductionHandoverDto> AcceptHandoverAsync(Guid id, long expectedVersion, string acceptedQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.HandoverAccept, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetHandoverAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("production handover"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.HandedOverBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "MFG-05 receiving step must be accepted by an independent actor."));
            var acc = Pos(acceptedQty, "acceptedQty");
            if (acc > Pos(cur.HandoverQty, "handoverQty")) throw new ErpException(new ErpError("mfg.handover.exceeds_sent", ErrorKind.Validation, "Accepted quantity cannot exceed handed-over quantity."));
            var next = cur with { AcceptedQty = DecimalText.Format(acc), Status = "accepted", AcceptedBy = actor };
            await store.UpdateHandoverAsync(next, acc, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "mfg.handover", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    // --- 4. ACCOUNTANCY: Product Cost Calc & AR/AP Invoice Clearing ---
    public Task<PagedResult<ProductCostCalcDto>> ListCostCalcsAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpModulesPermissions.CostClearingManage, ct).ConfigureAwait(false); return await store.ListCostCalcsAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<ProductCostCalcDto> CalculateProductCostAsync(string calcNo, string periodYm, string itemCode, string outputQty, string materialCost, string laborCost, string overheadCost, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.CostClearingManage, ct).ConfigureAwait(false);
            var oq = Pos(outputQty, "outputQty"); var mat = NonNeg(materialCost, "materialCost");
            var lab = NonNeg(laborCost, "laborCost"); var ovh = NonNeg(overheadCost, "overheadCost");
            var tot = mat + lab + ovh;
            var unit = RoundingPolicy.Default.Round(RoundingPolicy.Divide(tot, oq, "unitCost"), 8);
            var dto = new ProductCostCalcDto(ids.NewId(), Text(calcNo, "calcNo", 64), Text(periodYm, "periodYm", 7), Text(itemCode, "itemCode", 64), DecimalText.Format(oq), DecimalText.Format(mat), DecimalText.Format(lab), DecimalText.Format(ovh), DecimalText.Format(tot), DecimalText.Format(unit), "calculated", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertCostCalcAsync(dto, oq, mat, lab, ovh, tot, unit, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.cost_calc", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<PagedResult<InvoiceClearingDto>> ListClearingsAsync(PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpModulesPermissions.CostClearingManage, ct).ConfigureAwait(false); return await store.ListClearingsAsync(page, ct).ConfigureAwait(false); }, ct0);

    public Task<InvoiceClearingDto> CreateInvoiceClearingAsync(string clearingNo, string partyCode, string arInvoiceRef, string apInvoiceRef, string currencyCode, string clearingAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.CostClearingManage, ct).ConfigureAwait(false);
            var amt = Pos(clearingAmount, "clearingAmount");
            var dto = new InvoiceClearingDto(ids.NewId(), Text(clearingNo, "clearingNo", 64), Text(partyCode, "partyCode", 64), Text(arInvoiceRef, "arInvoiceRef", 64), Text(apInvoiceRef, "apInvoiceRef", 64), Currency(currencyCode), DecimalText.Format(amt), "draft", scopes.Current.RequiredUser.Value, null, null, 1);
            await store.InsertClearingAsync(dto, amt, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.clearing", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<InvoiceClearingDto> ApproveInvoiceClearingAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.CostClearingApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetClearingAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("invoice clearing"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Clearing creator cannot self-approve."));
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdateClearingAsync(next, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.clearing", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    // --- 5. HRM: Attendance Summary & Absence Statistics ---
    public Task<PagedResult<AttendanceSummaryDto>> ListAttendanceAsync(string? periodYm, PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpModulesPermissions.AttendanceManage, ct).ConfigureAwait(false); return await store.ListAttendanceAsync(periodYm, page, ct).ConfigureAwait(false); }, ct0);

    public Task<AttendanceSummaryDto> RecordAttendanceSummaryAsync(string employeeCode, string periodYm, string standardWorkDays, string actualWorkDays, string overtimeHours, string paidLeaveDays, string unpaidLeaveDays, string sickLeaveDays, int missingPunchCount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.AttendanceManage, ct).ConfigureAwait(false);
            if (missingPunchCount < 0) throw Invalid("missingPunchCount", ">= 0.");
            var std = Pos(standardWorkDays, "standardWorkDays"); var act = NonNeg(actualWorkDays, "actualWorkDays");
            var ot = NonNeg(overtimeHours, "overtimeHours"); var pl = NonNeg(paidLeaveDays, "paidLeaveDays");
            var ul = NonNeg(unpaidLeaveDays, "unpaidLeaveDays"); var sl = NonNeg(sickLeaveDays, "sickLeaveDays");
            var dto = new AttendanceSummaryDto(ids.NewId(), Text(employeeCode, "employeeCode", 64), Text(periodYm, "periodYm", 7), DecimalText.Format(std), DecimalText.Format(act), DecimalText.Format(ot), DecimalText.Format(pl), DecimalText.Format(ul), DecimalText.Format(sl), missingPunchCount, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertAttendanceAsync(dto, std, act, ot, pl, ul, sl, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "hrm.attendance", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<AttendanceSummaryDto> ApproveAttendanceAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.AttendanceApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetAttendanceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("attendance summary"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.MissingPunchCount > 0) throw new ErpException(new ErpError("hrm.attendance.unresolved_missing_punch", ErrorKind.Conflict, "Cannot approve attendance with unresolved missing clock punches."));
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Attendance recorder cannot self-approve."));
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdateAttendanceAsync(next, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "hrm.attendance", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    // --- 6. PAYROLL 3P (F3P): Group A Production / Group B Sales / Group C Indirect ---
    public Task<PagedResult<Payroll3PSheetDto>> ListF3PAsync(string? periodYm, PageRequest page, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(VerpModulesPermissions.Payroll3PManage, ct).ConfigureAwait(false); return await store.ListF3PAsync(periodYm, page, ct).ConfigureAwait(false); }, ct0);

    public Task<Payroll3PSheetDto> CalculateF3PSheetAsync(string sheetNo, string periodYm, string employeeCode, string p3Group, string p1Salary, string p2Salary, string param1, string param2, string param3, string param4, bool pnlClosed, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.Payroll3PManage, ct).ConfigureAwait(false);
            var p1 = NonNeg(p1Salary, "p1Salary"); var p2 = NonNeg(p2Salary, "p2Salary");
            decimal p3; string basis;
            if (p3Group == "production_a")
            {
                var (f, amt) = VerpModuleMath.ComputeF3PProduction(NonNeg(param1, "skill"), NonNeg(param2, "attendance"), NonNeg(param3, "attitude"), NonNeg(param4, "teamPool"), 1m);
                p3 = amt; basis = $"Group A SX: factor={DecimalText.Format(f)}, pool={param4}";
            }
            else if (p3Group == "sales_b")
            {
                var (tier, amt) = VerpModuleMath.ComputeF3PSalesCommission(pnlClosed, NonNeg(param1, "actualRev"), Pos(param2, "listRev"), NonNeg(param3, "rate"));
                p3 = amt; basis = $"Group B KD: tier={tier}, rate={param3}";
            }
            else if (p3Group == "indirect_c")
            {
                var (clamped, amt) = VerpModuleMath.ComputeF3PIndirect(NonNeg(param1, "p3Base"), NonNeg(param2, "perfPct"));
                p3 = amt; basis = $"Group C Indirect: base={param1}, clamped={DecimalText.Format(clamped)}%";
            }
            else throw Invalid("p3Group", "production_a|sales_b|indirect_c.");
            var tot = p1 + p2 + p3;
            var dto = new Payroll3PSheetDto(ids.NewId(), Text(sheetNo, "sheetNo", 64), Text(periodYm, "periodYm", 7), Text(employeeCode, "employeeCode", 64), p3Group, DecimalText.Format(p1), DecimalText.Format(p2), DecimalText.Format(p3), DecimalText.Format(tot), basis, "calculated", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertF3PAsync(dto, p1, p2, p3, tot, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "pay.f3p", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<Payroll3PSheetDto> ApproveF3PSheetAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(VerpModulesPermissions.Payroll3PApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetF3PAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("f3p sheet"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "PAY-05 F3P preparer cannot self-approve."));
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdateF3PAsync(next, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("pay.f3p.approved", "pay.f3p", id, "PAY-05", cur.SheetNo), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "pay.f3p", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("verp_mod.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static string Currency(string? v) => v is not null && v.Trim().Length == 3 ? v.Trim().ToUpperInvariant() : throw Invalid("currencyCode", "ISO 3.");
    private static decimal Pos(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d > 0m ? d : throw Invalid(f, "> 0.");
    private static decimal NonNeg(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d >= 0m ? d : throw Invalid(f, ">= 0.");
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "verp_mod.input.invalid", m));
}
