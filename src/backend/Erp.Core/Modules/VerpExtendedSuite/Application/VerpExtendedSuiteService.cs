using System.Security.Cryptography;
using System.Text;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpExtendedSuite.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.VerpExtendedSuite.Application;

public interface IVerpExtendedSuiteStore
{
    Task<IReadOnlyList<WorkStepDto>> ListWorkStepsAsync(CancellationToken ct);
    Task InsertWorkStepAsync(WorkStepDto d, decimal tq, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<ProductionPlanDto>> ListProductionPlansAsync(CancellationToken ct);
    Task InsertProductionPlanAsync(ProductionPlanDto d, decimal qty, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<ProductionAssignmentDto>> ListProductionAssignmentsAsync(CancellationToken ct);
    Task<ProductionAssignmentDto?> GetProductionAssignmentAsync(Guid id, CancellationToken ct);
    Task InsertProductionAssignmentAsync(ProductionAssignmentDto d, decimal qty, Guid actor, CancellationToken ct);
    Task UpdateProductionAssignmentProgressAsync(Guid id, decimal completedQty, string status, long version, CancellationToken ct);
    Task<IReadOnlyList<OutsourceRequestDto>> ListOutsourceRequestsAsync(CancellationToken ct);
    Task<OutsourceRequestDto?> GetOutsourceRequestAsync(Guid id, CancellationToken ct);
    Task InsertOutsourceRequestAsync(OutsourceRequestDto d, decimal qty, CancellationToken ct);
    Task UpdateOutsourceRequestAsync(Guid id, string status, Guid actor, long version, CancellationToken ct);
    Task<IReadOnlyList<LaborLogDto>> ListLaborLogsAsync(CancellationToken ct);
    Task InsertLaborLogAsync(LaborLogDto d, decimal hrs, decimal gq, Guid actor, CancellationToken ct);

    Task<IReadOnlyList<QualityStandardDto>> ListQualityStandardsAsync(CancellationToken ct);
    Task InsertQualityStandardAsync(QualityStandardDto d, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<AqlRuleDto>> ListAqlRulesAsync(CancellationToken ct);
    Task InsertAqlRuleAsync(AqlRuleDto d, decimal aql, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<CapaActionDto>> ListCapaActionsAsync(CancellationToken ct);
    Task<CapaActionDto?> GetCapaActionAsync(Guid id, CancellationToken ct);
    Task InsertCapaActionAsync(CapaActionDto d, CancellationToken ct);
    Task UpdateCapaActionAsync(Guid id, string status, Guid actor, long version, CancellationToken ct);
    Task<IReadOnlyList<CustomerComplaintDto>> ListComplaintsAsync(CancellationToken ct);
    Task InsertComplaintAsync(CustomerComplaintDto d, Guid actor, CancellationToken ct);
    Task ResolveComplaintAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<PurchaseSuggestionDto>> ListPurchaseSuggestionsAsync(CancellationToken ct);
    Task<PurchaseSuggestionDto?> GetPurchaseSuggestionAsync(Guid id, CancellationToken ct);
    Task InsertPurchaseSuggestionAsync(PurchaseSuggestionDto d, decimal qty, decimal? price, CancellationToken ct);
    Task UpdatePurchaseSuggestionAsync(Guid id, string status, Guid actor, long version, CancellationToken ct);
    Task<IReadOnlyList<OutsourcePoDto>> ListOutsourcePosAsync(CancellationToken ct);
    Task<OutsourcePoDto?> GetOutsourcePoAsync(Guid id, CancellationToken ct);
    Task InsertOutsourcePoAsync(OutsourcePoDto d, decimal fee, CancellationToken ct);
    Task UpdateOutsourcePoAsync(Guid id, string status, Guid actor, long version, CancellationToken ct);
    Task<IReadOnlyList<PriceTierRuleDto>> ListPriceTiersAsync(CancellationToken ct);
    Task InsertPriceTierAsync(PriceTierRuleDto d, decimal minQty, decimal up, decimal disc, decimal net, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<OrderCompletionVoucherDto>> ListCompletionVouchersAsync(CancellationToken ct);
    Task<OrderCompletionVoucherDto?> GetCompletionVoucherAsync(Guid id, CancellationToken ct);
    Task InsertCompletionVoucherAsync(OrderCompletionVoucherDto d, decimal amt, CancellationToken ct);
    Task UpdateCompletionVoucherAsync(Guid id, string status, Guid actor, long version, CancellationToken ct);

    Task<IReadOnlyList<OrderPnlDto>> ListOrderPnlsAsync(CancellationToken ct);
    Task<OrderPnlDto?> GetOrderPnlAsync(Guid id, CancellationToken ct);
    Task InsertOrderPnlAsync(OrderPnlDto d, decimal rev, decimal cogs, decimal exp, decimal np, CancellationToken ct);
    Task CloseOrderPnlAsync(Guid id, Guid actor, long version, CancellationToken ct);
    Task<IReadOnlyList<OverheadAllocationDto>> ListOverheadAllocationsAsync(CancellationToken ct);
    Task InsertOverheadAllocationAsync(OverheadAllocationDto d, decimal pool, decimal alloc, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<EinvoiceProviderConfigDto>> ListEinvoiceProvidersAsync(CancellationToken ct);
    Task InsertEinvoiceProviderAsync(EinvoiceProviderConfigDto d, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<GencodeRuleDto>> ListGencodeRulesAsync(CancellationToken ct);
    Task InsertGencodeRuleAsync(GencodeRuleDto d, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<WorkCalendarDto>> ListWorkCalendarAsync(CancellationToken ct);
    Task InsertWorkCalendarAsync(WorkCalendarDto d, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<SavedReportSnapshotDto>> ListSavedReportsAsync(CancellationToken ct);
    Task InsertSavedReportAsync(SavedReportSnapshotDto d, string summaryJson, Guid actor, CancellationToken ct);
    Task<IReadOnlyList<ImportMappingProfileDto>> ListImportMappingsAsync(CancellationToken ct);
    Task InsertImportMappingAsync(ImportMappingProfileDto d, Guid actor, CancellationToken ct);
}

public static class VerpExtendedMath
{
    public static decimal ComputeTierNetPrice(decimal unitPrice, decimal discountPct)
    {
        if (unitPrice < 0m || discountPct < 0m || discountPct > 100m)
            throw new ErpException(PlatformErrors.InvalidField("discountPct", "sal.price_tier.invalid", "Invalid unitPrice or discountPct."));
        return RoundingPolicy.Default.Round(RoundingPolicy.Multiply(unitPrice, 1m - RoundingPolicy.Divide(discountPct, 100m, "disc"), "netPrice"), 4);
    }

    public static decimal ComputeOrderNetProfit(decimal revenue, decimal cogs, decimal directExpense)
    {
        if (revenue < 0m || cogs < 0m || directExpense < 0m)
            throw new ErpException(PlatformErrors.InvalidField("revenue", "fin.order_pnl.invalid", "Revenue, COGS, and direct expense must be >= 0."));
        return RoundingPolicy.Default.Round(revenue - cogs - directExpense, 2);
    }

    public static AqlRuleDto? MatchAqlRule(int lotSize, string inspectionLevel, IReadOnlyList<AqlRuleDto> rules) =>
        rules.FirstOrDefault(r => lotSize >= r.LotMin && lotSize <= r.LotMax && string.Equals(r.InspectionLevel, inspectionLevel, StringComparison.OrdinalIgnoreCase));

    public static string ComputeSnapshotChecksum(string reportCode, string periodYm, string summaryJson) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{reportCode}|{periodYm}|{summaryJson}")));
}

[Capability("MFG-01"), Capability("MFG-02"), Capability("MFG-05"), Capability("QMS-01"), Capability("QMS-02"), Capability("QMS-03"), Capability("QMS-04"), Capability("PUR-01"), Capability("SAL-03"), Capability("SAL-06"), Capability("FIN-10"), Capability("CST-04"), Capability("TAX-03"), Capability("CFG-01"), Capability("BIA-01"), Capability("INT-01")]
public sealed class VerpExtendedSuiteService(
    ITransactionRunner transactions, IVerpExtendedSuiteStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<WorkStepDto>> ListWorkStepsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.MfgWorkStepManage, store.ListWorkStepsAsync, ct0);
    public Task<WorkStepDto> CreateWorkStepAsync(string stepCode, string stepName, string? moldCode, string targetQtyPerHour, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.MfgWorkStepManage, ct).ConfigureAwait(false);
            var tq = ParseDec(targetQtyPerHour, "targetQtyPerHour");
            if (tq <= 0m) throw new ErpException(PlatformErrors.InvalidField("targetQtyPerHour", "mfg.work_step.invalid", "Target productivity must be > 0."));
            var d = new WorkStepDto(ids.NewId(), stepCode.Trim(), stepName.Trim(), moldCode, DecimalText.Format(tq), 1);
            await store.InsertWorkStepAsync(d, tq, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<ProductionPlanDto>> ListProductionPlansAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.MfgPlanManage, store.ListProductionPlansAsync, ct0);
    public Task<ProductionPlanDto> CreateProductionPlanAsync(string planNo, string periodYm, string itemCode, string plannedQty, string shiftCode, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.MfgPlanManage, ct).ConfigureAwait(false);
            var q = ParseDec(plannedQty, "plannedQty");
            if (q <= 0m) throw new ErpException(PlatformErrors.InvalidField("plannedQty", "mfg.plan.invalid", "Planned qty must be > 0."));
            var d = new ProductionPlanDto(ids.NewId(), planNo.Trim(), periodYm.Trim(), itemCode.Trim(), DecimalText.Format(q), shiftCode.Trim(), "scheduled", 1);
            await store.InsertProductionPlanAsync(d, q, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<ProductionAssignmentDto>> ListProductionAssignmentsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.MfgPlanManage, store.ListProductionAssignmentsAsync, ct0);
    public Task<ProductionAssignmentDto> CreateProductionAssignmentAsync(string assignNo, string productionOrderNo, string stepCode, string workCenterCode, string assignedQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.MfgPlanManage, ct).ConfigureAwait(false);
            var q = ParseDec(assignedQty, "assignedQty");
            if (q <= 0m) throw new ErpException(PlatformErrors.InvalidField("assignedQty", "mfg.assignment.invalid", "Assigned qty must be > 0."));
            var d = new ProductionAssignmentDto(ids.NewId(), assignNo.Trim(), productionOrderNo.Trim(), stepCode.Trim(), workCenterCode.Trim(), DecimalText.Format(q), "0", "assigned", 1);
            await store.InsertProductionAssignmentAsync(d, q, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);
    public Task<ProductionAssignmentDto> ReportAssignmentProgressAsync(Guid id, long expectedVersion, string addCompletedQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.MfgPlanManage, ct).ConfigureAwait(false);
            var cur = await store.GetProductionAssignmentAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ProductionAssignment"));
            var assigned = ParseDec(cur.AssignedQty, "assignedQty");
            var done = ParseDec(cur.CompletedQty, "completedQty");
            var delta = ParseDec(addCompletedQty, "addCompletedQty");
            if (delta <= 0m || done + delta > assigned)
                throw new ErpException(PlatformErrors.InvalidField("addCompletedQty", "mfg.assignment.exceed_assigned", "Completed qty must be > 0 and <= assigned qty."));
            var nextDone = RoundingPolicy.Default.Round(done + delta, 4);
            var nextStatus = nextDone >= assigned ? "done" : "in_progress";
            await store.UpdateProductionAssignmentProgressAsync(id, nextDone, nextStatus, expectedVersion, ct).ConfigureAwait(false);
            var u = cur with { CompletedQty = DecimalText.Format(nextDone), Status = nextStatus, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "verp.record", u.Id, u.Version, null, null, null, null), ct).ConfigureAwait(false);
            return u;
        }, ct0);

    public Task<IReadOnlyList<OutsourceRequestDto>> ListOutsourceRequestsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.MfgOutsourceManage, store.ListOutsourceRequestsAsync, ct0);
    public Task<OutsourceRequestDto> CreateOutsourceRequestAsync(string outsourceNo, string outsourceKind, string productionOrderNo, string vendorCode, string itemOrStepCode, string qty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.MfgOutsourceManage, ct).ConfigureAwait(false);
            var q = ParseDec(qty, "qty");
            var d = new OutsourceRequestDto(ids.NewId(), outsourceNo.Trim(), outsourceKind, productionOrderNo.Trim(), vendorCode.Trim(), itemOrStepCode.Trim(), DecimalText.Format(q), "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertOutsourceRequestAsync(d, q, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);
    public Task<OutsourceRequestDto> ApproveOutsourceRequestAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.MfgOutsourceManage, ct).ConfigureAwait(false);
            var r = await store.GetOutsourceRequestAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("OutsourceRequest"));
            var actor = scopes.Current.RequiredUser.Value;
            if (r.CreatedBy == actor) throw new ErpException(new ErpError("mfg.outsource.sod_violation", ErrorKind.Forbidden, "Approver must differ from creator (SoD)."));
            await store.UpdateOutsourceRequestAsync(id, "approved", actor, expectedVersion, ct).ConfigureAwait(false);
            var u = r with { Status = "approved", ApprovedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "verp.record", u.Id, u.Version, null, null, null, null), ct).ConfigureAwait(false);
            return u;
        }, ct0);

    public Task<IReadOnlyList<LaborLogDto>> ListLaborLogsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.MfgPlanManage, store.ListLaborLogsAsync, ct0);
    public Task<LaborLogDto> CreateLaborLogAsync(string productionOrderNo, string stepCode, string employeeCode, DateOnly workDate, string hoursWorked, string goodQty, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.MfgPlanManage, ct).ConfigureAwait(false);
            var h = ParseDec(hoursWorked, "hoursWorked"); var g = ParseDec(goodQty, "goodQty");
            var d = new LaborLogDto(ids.NewId(), productionOrderNo.Trim(), stepCode.Trim(), employeeCode.Trim(), workDate, DecimalText.Format(h), DecimalText.Format(g));
            await store.InsertLaborLogAsync(d, h, g, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<QualityStandardDto>> ListQualityStandardsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.QmsStandardManage, store.ListQualityStandardsAsync, ct0);
    public Task<QualityStandardDto> CreateQualityStandardAsync(string standardCode, string standardName, string errorCode, string severity, string toleranceSpec, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.QmsStandardManage, ct).ConfigureAwait(false);
            var d = new QualityStandardDto(ids.NewId(), standardCode.Trim(), standardName.Trim(), errorCode.Trim(), severity, toleranceSpec.Trim());
            await store.InsertQualityStandardAsync(d, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<AqlRuleDto>> ListAqlRulesAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.QmsAqlManage, store.ListAqlRulesAsync, ct0);
    public Task<AqlRuleDto> CreateAqlRuleAsync(string ruleCode, int lotMin, int lotMax, string inspectionLevel, string aqlLevel, int sampleSize, int acceptNum, int rejectNum, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.QmsAqlManage, ct).ConfigureAwait(false);
            if (lotMax < lotMin || rejectNum <= acceptNum || sampleSize < 1) throw new ErpException(PlatformErrors.InvalidField("rejectNum", "qms.aql.invalid", "Invalid AQL rule."));
            var aql = ParseDec(aqlLevel, "aqlLevel");
            var d = new AqlRuleDto(ids.NewId(), ruleCode.Trim(), lotMin, lotMax, inspectionLevel, DecimalText.Format(aql), sampleSize, acceptNum, rejectNum);
            await store.InsertAqlRuleAsync(d, aql, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<CapaActionDto>> ListCapaActionsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.QmsCapaManage, store.ListCapaActionsAsync, ct0);
    public Task<CapaActionDto> CreateCapaActionAsync(string capaNo, string sourceBatchNo, string disposition, string rootCause, string correctivePlan, DateOnly dueDate, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.QmsCapaManage, ct).ConfigureAwait(false);
            var d = new CapaActionDto(ids.NewId(), capaNo.Trim(), sourceBatchNo.Trim(), disposition, rootCause.Trim(), correctivePlan.Trim(), dueDate, "open", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertCapaActionAsync(d, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);
    public Task<CapaActionDto> VerifyCloseCapaAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.QmsCapaManage, ct).ConfigureAwait(false);
            var c = await store.GetCapaActionAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("CapaAction"));
            var actor = scopes.Current.RequiredUser.Value;
            if (c.CreatedBy == actor) throw new ErpException(new ErpError("qms.capa.sod_violation", ErrorKind.Forbidden, "Verifier must differ from creator (SoD)."));
            await store.UpdateCapaActionAsync(id, "verified_closed", actor, expectedVersion, ct).ConfigureAwait(false);
            var u = c with { Status = "verified_closed", VerifiedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "verp.record", u.Id, u.Version, null, null, null, null), ct).ConfigureAwait(false);
            return u;
        }, ct0);

    public Task<IReadOnlyList<CustomerComplaintDto>> ListComplaintsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.QmsComplaintManage, store.ListComplaintsAsync, ct0);
    public Task<CustomerComplaintDto> CreateComplaintAsync(string complaintNo, string customerCode, string salesOrderRef, string defectSummary, string? linkedCapaNo, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.QmsComplaintManage, ct).ConfigureAwait(false);
            var d = new CustomerComplaintDto(ids.NewId(), complaintNo.Trim(), customerCode.Trim(), salesOrderRef.Trim(), defectSummary.Trim(), linkedCapaNo, "open");
            await store.InsertComplaintAsync(d, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);
    public Task<bool> ResolveComplaintAsync(Guid id, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.QmsComplaintManage, ct).ConfigureAwait(false);
            await store.ResolveComplaintAsync(id, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "qms.complaint", id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return true;
        }, ct0);

    public Task<IReadOnlyList<PurchaseSuggestionDto>> ListPurchaseSuggestionsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.PurSuggestManage, store.ListPurchaseSuggestionsAsync, ct0);
    public Task<PurchaseSuggestionDto> CreatePurchaseSuggestionAsync(string suggestNo, string sourceRef, string itemCode, string suggestedQty, string? bestVendorCode, string? bestUnitPrice, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.PurSuggestManage, ct).ConfigureAwait(false);
            var q = ParseDec(suggestedQty, "suggestedQty");
            decimal? bp = string.IsNullOrWhiteSpace(bestUnitPrice) ? null : ParseDec(bestUnitPrice, "bestUnitPrice");
            var d = new PurchaseSuggestionDto(ids.NewId(), suggestNo.Trim(), sourceRef.Trim(), itemCode.Trim(), DecimalText.Format(q), bestVendorCode, bp is null ? null : DecimalText.Format(bp.Value), "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertPurchaseSuggestionAsync(d, q, bp, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);
    public Task<PurchaseSuggestionDto> ApprovePurchaseSuggestionAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.PurSuggestManage, ct).ConfigureAwait(false);
            var s = await store.GetPurchaseSuggestionAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("PurchaseSuggestion"));
            var actor = scopes.Current.RequiredUser.Value;
            if (s.CreatedBy == actor) throw new ErpException(new ErpError("pur.suggest.sod_violation", ErrorKind.Forbidden, "Approver must differ from creator (SoD)."));
            await store.UpdatePurchaseSuggestionAsync(id, "approved", actor, expectedVersion, ct).ConfigureAwait(false);
            var u = s with { Status = "approved", ApprovedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "verp.record", u.Id, u.Version, null, null, null, null), ct).ConfigureAwait(false);
            return u;
        }, ct0);
    public Task<PurchaseSuggestionDto> ConvertPurchaseSuggestionToPoAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.PurSuggestManage, ct).ConfigureAwait(false);
            var s = await store.GetPurchaseSuggestionAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("PurchaseSuggestion"));
            if (s.Status != "approved") throw new ErpException(new ErpError("pur.suggest.not_approved", ErrorKind.Conflict, "Only approved suggestions can be converted to PO."));
            await store.UpdatePurchaseSuggestionAsync(id, "converted_po", s.ApprovedBy ?? scopes.Current.RequiredUser.Value, expectedVersion, ct).ConfigureAwait(false);
            var u = s with { Status = "converted_po", Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "verp.record", u.Id, u.Version, null, null, null, null), ct).ConfigureAwait(false);
            return u;
        }, ct0);

    public Task<IReadOnlyList<OutsourcePoDto>> ListOutsourcePosAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.PurSuggestManage, store.ListOutsourcePosAsync, ct0);
    public Task<OutsourcePoDto> CreateOutsourcePoAsync(string poNo, string outsourceReqNo, string vendorCode, string serviceFeeVnd, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.PurSuggestManage, ct).ConfigureAwait(false);
            var fee = ParseDec(serviceFeeVnd, "serviceFeeVnd");
            if (fee < 0m) throw new ErpException(PlatformErrors.InvalidField("serviceFeeVnd", "pur.outsource_po.invalid", "Service fee must be >= 0."));
            var d = new OutsourcePoDto(ids.NewId(), poNo.Trim(), outsourceReqNo.Trim(), vendorCode.Trim(), DecimalText.Format(fee), "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertOutsourcePoAsync(d, fee, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);
    public Task<OutsourcePoDto> ApproveOutsourcePoAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.PurSuggestManage, ct).ConfigureAwait(false);
            var p = await store.GetOutsourcePoAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("OutsourcePo"));
            var actor = scopes.Current.RequiredUser.Value;
            if (p.CreatedBy == actor) throw new ErpException(new ErpError("pur.outsource_po.sod_violation", ErrorKind.Forbidden, "Approver must differ from creator (SoD)."));
            await store.UpdateOutsourcePoAsync(id, "approved", actor, expectedVersion, ct).ConfigureAwait(false);
            var u = p with { Status = "approved", ApprovedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "verp.record", u.Id, u.Version, null, null, null, null), ct).ConfigureAwait(false);
            return u;
        }, ct0);

    public Task<IReadOnlyList<PriceTierRuleDto>> ListPriceTiersAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.SalPriceTierManage, store.ListPriceTiersAsync, ct0);
    public Task<PriceTierRuleDto> CreatePriceTierAsync(string ruleCode, string itemCode, string minQty, string unitPrice, string discountPct, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.SalPriceTierManage, ct).ConfigureAwait(false);
            var mq = ParseDec(minQty, "minQty"); var up = ParseDec(unitPrice, "unitPrice"); var dp = ParseDec(discountPct, "discountPct");
            var net = VerpExtendedMath.ComputeTierNetPrice(up, dp);
            var d = new PriceTierRuleDto(ids.NewId(), ruleCode.Trim(), itemCode.Trim(), DecimalText.Format(mq), DecimalText.Format(up), DecimalText.Format(dp), DecimalText.Format(net));
            await store.InsertPriceTierAsync(d, mq, up, dp, net, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<OrderCompletionVoucherDto>> ListCompletionVouchersAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.SalCompletionManage, store.ListCompletionVouchersAsync, ct0);
    public Task<OrderCompletionVoucherDto> CreateCompletionVoucherAsync(string voucherNo, string salesOrderNo, string customerCode, string acceptedAmountVnd, DateOnly completionDate, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.SalCompletionManage, ct).ConfigureAwait(false);
            var amt = ParseDec(acceptedAmountVnd, "acceptedAmountVnd");
            var d = new OrderCompletionVoucherDto(ids.NewId(), voucherNo.Trim(), salesOrderNo.Trim(), customerCode.Trim(), DecimalText.Format(amt), completionDate, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertCompletionVoucherAsync(d, amt, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);
    public Task<OrderCompletionVoucherDto> ConfirmCompletionVoucherAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.SalCompletionManage, ct).ConfigureAwait(false);
            var v = await store.GetCompletionVoucherAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("OrderCompletionVoucher"));
            var actor = scopes.Current.RequiredUser.Value;
            if (v.CreatedBy == actor) throw new ErpException(new ErpError("sal.completion.sod_violation", ErrorKind.Forbidden, "Confirmer must differ from creator (SoD)."));
            await store.UpdateCompletionVoucherAsync(id, "confirmed", actor, expectedVersion, ct).ConfigureAwait(false);
            var u = v with { Status = "confirmed", ConfirmedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "verp.record", u.Id, u.Version, null, null, null, null), ct).ConfigureAwait(false);
            return u;
        }, ct0);

    public Task<IReadOnlyList<OrderPnlDto>> ListOrderPnlsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.FinOrderPnlManage, store.ListOrderPnlsAsync, ct0);
    public Task<OrderPnlDto> CreateOrderPnlAsync(string pnlNo, string periodYm, string salesOrderNo, string revenueVnd, string cogsVnd, string directExpenseVnd, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.FinOrderPnlManage, ct).ConfigureAwait(false);
            var rev = ParseDec(revenueVnd, "revenueVnd"); var cogs = ParseDec(cogsVnd, "cogsVnd"); var de = ParseDec(directExpenseVnd, "directExpenseVnd");
            var np = VerpExtendedMath.ComputeOrderNetProfit(rev, cogs, de);
            var d = new OrderPnlDto(ids.NewId(), pnlNo.Trim(), periodYm.Trim(), salesOrderNo.Trim(), DecimalText.Format(rev), DecimalText.Format(cogs), DecimalText.Format(de), DecimalText.Format(np), false, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertOrderPnlAsync(d, rev, cogs, de, np, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);
    public Task<OrderPnlDto> CloseOrderPnlAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.FinOrderPnlManage, ct).ConfigureAwait(false);
            var p = await store.GetOrderPnlAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("OrderPnl"));
            var actor = scopes.Current.RequiredUser.Value;
            if (p.CreatedBy == actor) throw new ErpException(new ErpError("fin.order_pnl.sod_violation", ErrorKind.Forbidden, "Closer must differ from creator (SoD)."));
            await store.CloseOrderPnlAsync(id, actor, expectedVersion, ct).ConfigureAwait(false);
            var u = p with { PnlClosed = true, ClosedBy = actor, Version = expectedVersion + 1 };
            await idempotency.CompleteAsync(new(200, "verp.record", u.Id, u.Version, null, null, null, null), ct).ConfigureAwait(false);
            return u;
        }, ct0);

    public Task<IReadOnlyList<OverheadAllocationDto>> ListOverheadAllocationsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.FinOverheadManage, store.ListOverheadAllocationsAsync, ct0);
    public Task<OverheadAllocationDto> CreateOverheadAllocationAsync(string allocNo, string periodYm, string basis, string poolAmountVnd, string targetCostCenter, string allocatedAmountVnd, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.FinOverheadManage, ct).ConfigureAwait(false);
            var pool = ParseDec(poolAmountVnd, "poolAmountVnd"); var alloc = ParseDec(allocatedAmountVnd, "allocatedAmountVnd");
            if (alloc > pool) throw new ErpException(PlatformErrors.InvalidField("allocatedAmountVnd", "fin.overhead.exceed_pool", "Allocated amount cannot exceed pool."));
            var d = new OverheadAllocationDto(ids.NewId(), allocNo.Trim(), periodYm.Trim(), basis, DecimalText.Format(pool), targetCostCenter.Trim(), DecimalText.Format(alloc), "posted");
            await store.InsertOverheadAllocationAsync(d, pool, alloc, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<EinvoiceProviderConfigDto>> ListEinvoiceProvidersAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.TaxProviderManage, store.ListEinvoiceProvidersAsync, ct0);
    public Task<EinvoiceProviderConfigDto> CreateEinvoiceProviderAsync(string providerCode, string endpointUrl, string vaultSecretRef, string invoiceSeries, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.TaxProviderManage, ct).ConfigureAwait(false);
            if (!endpointUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) throw new ErpException(PlatformErrors.InvalidField("endpointUrl", "tax.provider.https_required", "Endpoint must use HTTPS."));
            if (!vaultSecretRef.StartsWith("vault://", StringComparison.OrdinalIgnoreCase)) throw new ErpException(PlatformErrors.InvalidField("vaultSecretRef", "tax.provider.vault_required", "Secret must use vault:// reference."));
            var d = new EinvoiceProviderConfigDto(ids.NewId(), providerCode.Trim(), endpointUrl.Trim(), vaultSecretRef.Trim(), invoiceSeries.Trim(), true);
            await store.InsertEinvoiceProviderAsync(d, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<GencodeRuleDto>> ListGencodeRulesAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.CfgGencodeCalendarManage, store.ListGencodeRulesAsync, ct0);
    public Task<GencodeRuleDto> CreateGencodeRuleAsync(string objectType, string prefix, string dateFormat, int seqDigits, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.CfgGencodeCalendarManage, ct).ConfigureAwait(false);
            var d = new GencodeRuleDto(ids.NewId(), objectType.Trim(), prefix.Trim(), dateFormat.Trim(), seqDigits, 1);
            await store.InsertGencodeRuleAsync(d, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<WorkCalendarDto>> ListWorkCalendarAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.CfgGencodeCalendarManage, store.ListWorkCalendarAsync, ct0);
    public Task<WorkCalendarDto> CreateWorkCalendarAsync(DateOnly holidayDate, string holidayName, bool isPaidHoliday, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.CfgGencodeCalendarManage, ct).ConfigureAwait(false);
            var d = new WorkCalendarDto(ids.NewId(), holidayDate, holidayName.Trim(), isPaidHoliday);
            await store.InsertWorkCalendarAsync(d, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<SavedReportSnapshotDto>> ListSavedReportsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.BiaSavedReportManage, store.ListSavedReportsAsync, ct0);
    public Task<SavedReportSnapshotDto> CreateSavedReportAsync(string snapshotNo, string reportCode, string periodYm, string summaryJson, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.BiaSavedReportManage, ct).ConfigureAwait(false);
            var cs = VerpExtendedMath.ComputeSnapshotChecksum(reportCode.Trim(), periodYm.Trim(), summaryJson);
            var d = new SavedReportSnapshotDto(ids.NewId(), snapshotNo.Trim(), reportCode.Trim(), periodYm.Trim(), cs, DateTimeOffset.UtcNow);
            await store.InsertSavedReportAsync(d, summaryJson, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    public Task<IReadOnlyList<ImportMappingProfileDto>> ListImportMappingsAsync(CancellationToken ct0) => Q(VerpExtendedPermissions.IntImportMappingManage, store.ListImportMappingsAsync, ct0);
    public Task<ImportMappingProfileDto> CreateImportMappingAsync(string profileCode, string targetEntity, string sourceFormat, string columnMapJson, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany(); await permissions.RequireAsync(VerpExtendedPermissions.IntImportMappingManage, ct).ConfigureAwait(false);
            var d = new ImportMappingProfileDto(ids.NewId(), profileCode.Trim(), targetEntity.Trim(), sourceFormat, columnMapJson);
            await store.InsertImportMappingAsync(d, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "verp.record", d.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return d;
        }, ct0);

    private Task<IReadOnlyList<T>> Q<T>(PermissionKey perm, Func<CancellationToken, Task<IReadOnlyList<T>>> fn, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(perm, ct).ConfigureAwait(false); return await fn(ct).ConfigureAwait(false); }, ct0);
    private void RequireCompany() { _ = scopes.Current.RequiredTenant; _ = scopes.Current.RequiredCompany; }
    private static decimal ParseDec(string raw, string field) =>
        DecimalText.TryParse(raw, 8, 20, out var d) ? d : throw new ErpException(PlatformErrors.InvalidField(field, "platform.invalid_decimal", "Invalid decimal value."));
}
