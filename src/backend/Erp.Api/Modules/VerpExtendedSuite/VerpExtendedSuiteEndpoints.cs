using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpExtendedSuite.Application;

namespace Erp.Api.Modules.VerpExtendedSuite;

public sealed record CreateWorkStepRequest(string StepCode, string StepName, string? MoldCode, string TargetQtyPerHour);
public sealed record CreateProductionPlanRequest(string PlanNo, string PeriodYm, string ItemCode, string PlannedQty, string ShiftCode);
public sealed record CreateProductionAssignmentRequest(string AssignNo, string ProductionOrderNo, string StepCode, string WorkCenterCode, string AssignedQty);
public sealed record ReportAssignmentProgressRequest(string AddCompletedQty);
public sealed record CreateOutsourceRequestBody(string OutsourceNo, string OutsourceKind, string ProductionOrderNo, string VendorCode, string ItemOrStepCode, string Qty);
public sealed record CreateLaborLogRequest(string ProductionOrderNo, string StepCode, string EmployeeCode, DateOnly WorkDate, string HoursWorked, string GoodQty);
public sealed record CreateQualityStandardRequest(string StandardCode, string StandardName, string ErrorCode, string Severity, string ToleranceSpec);
public sealed record CreateAqlRuleRequest(string RuleCode, int LotMin, int LotMax, string InspectionLevel, string AqlLevel, int SampleSize, int AcceptNum, int RejectNum);
public sealed record CreateCapaActionRequest(string CapaNo, string SourceBatchNo, string Disposition, string RootCause, string CorrectivePlan, DateOnly DueDate);
public sealed record CreateCustomerComplaintRequest(string ComplaintNo, string CustomerCode, string SalesOrderRef, string DefectSummary, string? LinkedCapaNo);
public sealed record CreatePurchaseSuggestionRequest(string SuggestNo, string SourceRef, string ItemCode, string SuggestedQty, string? BestVendorCode, string? BestUnitPrice);
public sealed record CreateOutsourcePoRequest(string PoNo, string OutsourceReqNo, string VendorCode, string ServiceFeeVnd);
public sealed record CreatePriceTierRuleRequest(string RuleCode, string ItemCode, string MinQty, string UnitPrice, string DiscountPct);
public sealed record CreateCompletionVoucherRequest(string VoucherNo, string SalesOrderNo, string CustomerCode, string AcceptedAmountVnd, DateOnly CompletionDate);
public sealed record CreateOrderPnlRequest(string PnlNo, string PeriodYm, string SalesOrderNo, string RevenueVnd, string CogsVnd, string DirectExpenseVnd);
public sealed record CreateOverheadAllocationRequest(string AllocNo, string PeriodYm, string Basis, string PoolAmountVnd, string TargetCostCenter, string AllocatedAmountVnd);
public sealed record CreateEinvoiceProviderRequest(string ProviderCode, string EndpointUrl, string VaultSecretRef, string InvoiceSeries);
public sealed record CreateGencodeRuleRequest(string ObjectType, string Prefix, string DateFormat, int SeqDigits);
public sealed record CreateWorkCalendarRequest(DateOnly HolidayDate, string HolidayName, bool IsPaidHoliday);
public sealed record CreateSavedReportRequest(string SnapshotNo, string ReportCode, string PeriodYm, string SummaryJson);
public sealed record CreateImportMappingRequest(string ProfileCode, string TargetEntity, string SourceFormat, string ColumnMapJson);

[Capability("MFG-01"), Capability("MFG-02"), Capability("MFG-05"), Capability("QMS-01"), Capability("QMS-02"), Capability("QMS-03"), Capability("QMS-04"), Capability("PUR-01"), Capability("SAL-03"), Capability("SAL-06"), Capability("FIN-10"), Capability("CST-04"), Capability("TAX-03"), Capability("CFG-01"), Capability("BIA-01"), Capability("INT-01")]
public static class VerpExtendedSuiteEndpoints
{
    public static RouteGroupBuilder MapCompanyVerpExtendedSuite(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/verp-suite").WithTags("VerpExtendedSuite");

        g.MapGet("/mfg/work-steps", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListWorkStepsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/mfg/work-steps", async (HttpContext http, VerpExtendedSuiteService h, CreateWorkStepRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateWorkStepAsync(b.StepCode, b.StepName, b.MoldCode, b.TargetQtyPerHour, ct).ConfigureAwait(false))).RequireIdempotency("mfg.work_step.create");

        g.MapGet("/mfg/plans", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListProductionPlansAsync(ct).ConfigureAwait(false)));
        g.MapPost("/mfg/plans", async (HttpContext http, VerpExtendedSuiteService h, CreateProductionPlanRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateProductionPlanAsync(b.PlanNo, b.PeriodYm, b.ItemCode, b.PlannedQty, b.ShiftCode, ct).ConfigureAwait(false))).RequireIdempotency("mfg.plan.create");

        g.MapGet("/mfg/assignments", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListProductionAssignmentsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/mfg/assignments", async (HttpContext http, VerpExtendedSuiteService h, CreateProductionAssignmentRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateProductionAssignmentAsync(b.AssignNo, b.ProductionOrderNo, b.StepCode, b.WorkCenterCode, b.AssignedQty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("mfg.assignment.create").WithEntityVersion();
        g.MapPost("/mfg/assignments/{id:guid}/complete", async (HttpContext http, VerpExtendedSuiteService h, Guid id, ReportAssignmentProgressRequest b, CancellationToken ct) =>
        {
            var r = await h.ReportAssignmentProgressAsync(id, http.Request.RequireIfMatch(), b.AddCompletedQty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("mfg.assignment.complete").WithEntityVersion(true);

        g.MapGet("/mfg/outsource", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListOutsourceRequestsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/mfg/outsource", async (HttpContext http, VerpExtendedSuiteService h, CreateOutsourceRequestBody b, CancellationToken ct) =>
        {
            var r = await h.CreateOutsourceRequestAsync(b.OutsourceNo, b.OutsourceKind, b.ProductionOrderNo, b.VendorCode, b.ItemOrStepCode, b.Qty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("mfg.outsource.create").WithEntityVersion();
        g.MapPost("/mfg/outsource/{id:guid}/approve", async (HttpContext http, VerpExtendedSuiteService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveOutsourceRequestAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("mfg.outsource.approve").WithEntityVersion(true);

        g.MapGet("/mfg/labor-logs", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListLaborLogsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/mfg/labor-logs", async (HttpContext http, VerpExtendedSuiteService h, CreateLaborLogRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateLaborLogAsync(b.ProductionOrderNo, b.StepCode, b.EmployeeCode, b.WorkDate, b.HoursWorked, b.GoodQty, ct).ConfigureAwait(false))).RequireIdempotency("mfg.labor_log.create");

        g.MapGet("/qms/standards", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListQualityStandardsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/qms/standards", async (HttpContext http, VerpExtendedSuiteService h, CreateQualityStandardRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateQualityStandardAsync(b.StandardCode, b.StandardName, b.ErrorCode, b.Severity, b.ToleranceSpec, ct).ConfigureAwait(false))).RequireIdempotency("qms.standard.create");

        g.MapGet("/qms/aql-rules", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListAqlRulesAsync(ct).ConfigureAwait(false)));
        g.MapPost("/qms/aql-rules", async (HttpContext http, VerpExtendedSuiteService h, CreateAqlRuleRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateAqlRuleAsync(b.RuleCode, b.LotMin, b.LotMax, b.InspectionLevel, b.AqlLevel, b.SampleSize, b.AcceptNum, b.RejectNum, ct).ConfigureAwait(false))).RequireIdempotency("qms.aql.create");

        g.MapGet("/qms/capa", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListCapaActionsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/qms/capa", async (HttpContext http, VerpExtendedSuiteService h, CreateCapaActionRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateCapaActionAsync(b.CapaNo, b.SourceBatchNo, b.Disposition, b.RootCause, b.CorrectivePlan, b.DueDate, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("qms.capa.create").WithEntityVersion();
        g.MapPost("/qms/capa/{id:guid}/verify-close", async (HttpContext http, VerpExtendedSuiteService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.VerifyCloseCapaAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("qms.capa.close").WithEntityVersion(true);

        g.MapGet("/qms/complaints", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListComplaintsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/qms/complaints", async (HttpContext http, VerpExtendedSuiteService h, CreateCustomerComplaintRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateComplaintAsync(b.ComplaintNo, b.CustomerCode, b.SalesOrderRef, b.DefectSummary, b.LinkedCapaNo, ct).ConfigureAwait(false))).RequireIdempotency("qms.complaint.create");
        g.MapPost("/qms/complaints/{id:guid}/resolve", async (VerpExtendedSuiteService h, Guid id, CancellationToken ct) =>
        {
            await h.ResolveComplaintAsync(id, ct).ConfigureAwait(false);
            return TypedResults.Ok(new { id, status = "resolved" });
        }).RequireIdempotency("qms.complaint.resolve");

        g.MapGet("/pur/suggestions", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListPurchaseSuggestionsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/pur/suggestions", async (HttpContext http, VerpExtendedSuiteService h, CreatePurchaseSuggestionRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePurchaseSuggestionAsync(b.SuggestNo, b.SourceRef, b.ItemCode, b.SuggestedQty, b.BestVendorCode, b.BestUnitPrice, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("pur.suggest.create").WithEntityVersion();
        g.MapPost("/pur/suggestions/{id:guid}/approve", async (HttpContext http, VerpExtendedSuiteService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApprovePurchaseSuggestionAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("pur.suggest.approve").WithEntityVersion(true);
        g.MapPost("/pur/suggestions/{id:guid}/convert", async (HttpContext http, VerpExtendedSuiteService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ConvertPurchaseSuggestionToPoAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("pur.suggest.convert").WithEntityVersion(true);

        g.MapGet("/pur/outsource-pos", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListOutsourcePosAsync(ct).ConfigureAwait(false)));
        g.MapPost("/pur/outsource-pos", async (HttpContext http, VerpExtendedSuiteService h, CreateOutsourcePoRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateOutsourcePoAsync(b.PoNo, b.OutsourceReqNo, b.VendorCode, b.ServiceFeeVnd, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("pur.outsource_po.create").WithEntityVersion();
        g.MapPost("/pur/outsource-pos/{id:guid}/approve", async (HttpContext http, VerpExtendedSuiteService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveOutsourcePoAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("pur.outsource_po.approve").WithEntityVersion(true);

        g.MapGet("/sal/price-tiers", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListPriceTiersAsync(ct).ConfigureAwait(false)));
        g.MapPost("/sal/price-tiers", async (HttpContext http, VerpExtendedSuiteService h, CreatePriceTierRuleRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreatePriceTierAsync(b.RuleCode, b.ItemCode, b.MinQty, b.UnitPrice, b.DiscountPct, ct).ConfigureAwait(false))).RequireIdempotency("sal.price_tier.create");

        g.MapGet("/sal/completions", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListCompletionVouchersAsync(ct).ConfigureAwait(false)));
        g.MapPost("/sal/completions", async (HttpContext http, VerpExtendedSuiteService h, CreateCompletionVoucherRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateCompletionVoucherAsync(b.VoucherNo, b.SalesOrderNo, b.CustomerCode, b.AcceptedAmountVnd, b.CompletionDate, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("sal.completion.create").WithEntityVersion();
        g.MapPost("/sal/completions/{id:guid}/confirm", async (HttpContext http, VerpExtendedSuiteService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ConfirmCompletionVoucherAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("sal.completion.confirm").WithEntityVersion(true);

        g.MapGet("/fin/order-pnl", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListOrderPnlsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/fin/order-pnl", async (HttpContext http, VerpExtendedSuiteService h, CreateOrderPnlRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateOrderPnlAsync(b.PnlNo, b.PeriodYm, b.SalesOrderNo, b.RevenueVnd, b.CogsVnd, b.DirectExpenseVnd, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("fin.order_pnl.create").WithEntityVersion();
        g.MapPost("/fin/order-pnl/{id:guid}/close", async (HttpContext http, VerpExtendedSuiteService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.CloseOrderPnlAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("fin.order_pnl.close").WithEntityVersion(true);

        g.MapGet("/fin/overheads", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListOverheadAllocationsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/fin/overheads", async (HttpContext http, VerpExtendedSuiteService h, CreateOverheadAllocationRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateOverheadAllocationAsync(b.AllocNo, b.PeriodYm, b.Basis, b.PoolAmountVnd, b.TargetCostCenter, b.AllocatedAmountVnd, ct).ConfigureAwait(false))).RequireIdempotency("fin.overhead.create");

        g.MapGet("/tax/providers", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListEinvoiceProvidersAsync(ct).ConfigureAwait(false)));
        g.MapPost("/tax/providers", async (HttpContext http, VerpExtendedSuiteService h, CreateEinvoiceProviderRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateEinvoiceProviderAsync(b.ProviderCode, b.EndpointUrl, b.VaultSecretRef, b.InvoiceSeries, ct).ConfigureAwait(false))).RequireIdempotency("tax.provider.create");

        g.MapGet("/cfg/gencode-rules", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListGencodeRulesAsync(ct).ConfigureAwait(false)));
        g.MapPost("/cfg/gencode-rules", async (HttpContext http, VerpExtendedSuiteService h, CreateGencodeRuleRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateGencodeRuleAsync(b.ObjectType, b.Prefix, b.DateFormat, b.SeqDigits, ct).ConfigureAwait(false))).RequireIdempotency("cfg.gencode.create");

        g.MapGet("/cfg/work-calendar", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListWorkCalendarAsync(ct).ConfigureAwait(false)));
        g.MapPost("/cfg/work-calendar", async (HttpContext http, VerpExtendedSuiteService h, CreateWorkCalendarRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateWorkCalendarAsync(b.HolidayDate, b.HolidayName, b.IsPaidHoliday, ct).ConfigureAwait(false))).RequireIdempotency("cfg.calendar.create");

        g.MapGet("/bia/saved-reports", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListSavedReportsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/bia/saved-reports", async (HttpContext http, VerpExtendedSuiteService h, CreateSavedReportRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateSavedReportAsync(b.SnapshotNo, b.ReportCode, b.PeriodYm, b.SummaryJson, ct).ConfigureAwait(false))).RequireIdempotency("bia.saved_report.create");

        g.MapGet("/int/import-mappings", async (VerpExtendedSuiteService h, CancellationToken ct) => TypedResults.Ok(await h.ListImportMappingsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/int/import-mappings", async (HttpContext http, VerpExtendedSuiteService h, CreateImportMappingRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateImportMappingAsync(b.ProfileCode, b.TargetEntity, b.SourceFormat, b.ColumnMapJson, ct).ConfigureAwait(false))).RequireIdempotency("int.import_mapping.create");

        return company;
    }
}
