using Erp.Api.Http;
using Erp.BuildingBlocks.Paging;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpModules.Application;

namespace Erp.Api.Modules.VerpModules;

public sealed record CreatePoAssignmentRequest(string AssignmentNo, string SuggestRefNo, string SupplierCode, Guid AssigneeUserId, string CurrencyCode, string QuotedPrice, string DeliveryFee, string OtherFee, string TaxAmount);
public sealed record CreatePackageRequest(string PackageCode, string WarehouseCode, string LocationPathCode, string ItemCode, string PrimaryQty, string SecondaryQty, DateOnly? ExpiryDate);
public sealed record SplitPackageRequest(string SplitPrimaryQty, string ChildCodeA, string ChildCodeB);
public sealed record CreateHandoverRequest(string HandoverNo, string ProductionOrderNo, string FromStepCode, string ToStepCode, string ItemCode, string HandoverQty);
public sealed record AcceptHandoverRequest(string AcceptedQty);
public sealed record CalcProductCostRequest(string CalcNo, string PeriodYm, string ItemCode, string OutputQty, string MaterialCost, string LaborCost, string OverheadCost);
public sealed record CreateClearingRequest(string ClearingNo, string PartyCode, string ArInvoiceRef, string ApInvoiceRef, string CurrencyCode, string ClearingAmount);
public sealed record RecordAttendanceRequest(string EmployeeCode, string PeriodYm, string StandardWorkDays, string ActualWorkDays, string OvertimeHours, string PaidLeaveDays, string UnpaidLeaveDays, string SickLeaveDays, int MissingPunchCount);
public sealed record CalcF3PRequest(string SheetNo, string PeriodYm, string EmployeeCode, string P3Group, string P1Salary, string P2Salary, string Param1, string Param2, string Param3, string Param4, bool PnlClosed);

[Capability("PUR-02"), Capability("INV-02"), Capability("MFG-05"), Capability("CST-04"), Capability("HRM-05"), Capability("PAY-02")]
public static class VerpModulesEndpoints
{
    public static RouteGroupBuilder MapCompanyVerpModules(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/verp-modules").WithTags("VerpPerModulePractices");

        g.MapGet("/po-assignments", async (VerpModulesService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListPoAssignmentsAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListPoAssignments");
        g.MapPost("/po-assignments", async (HttpContext http, VerpModulesService h, CreatePoAssignmentRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePoAssignmentAsync(b.AssignmentNo, b.SuggestRefNo, b.SupplierCode, b.AssigneeUserId, b.CurrencyCode, b.QuotedPrice, b.DeliveryFee, b.OtherFee, b.TaxAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreatePoAssignment").RequireIdempotency("pur.assignment.create").WithEntityVersion();
        g.MapPost("/po-assignments/{id:guid}/{step}", async (HttpContext http, VerpModulesService h, Guid id, string step, CancellationToken ct) =>
        {
            var r = await h.CheckOrApprovePoAssignmentAsync(id, http.Request.RequireIfMatch(), step, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("CheckOrApprovePoAssignment").RequireIdempotency("pur.assignment.approve").WithEntityVersion(true);

        g.MapGet("/packages", async (VerpModulesService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListPackagesAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListStockPackages");
        g.MapPost("/packages", async (HttpContext http, VerpModulesService h, CreatePackageRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePackageAsync(b.PackageCode, b.WarehouseCode, b.LocationPathCode, b.ItemCode, b.PrimaryQty, b.SecondaryQty, b.ExpiryDate, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateStockPackage").RequireIdempotency("inv.package.create").WithEntityVersion();
        g.MapPost("/packages/{id:guid}/split", async (HttpContext http, VerpModulesService h, Guid id, SplitPackageRequest b, CancellationToken ct) =>
        {
            var items = await h.SplitPackageAsync(id, http.Request.RequireIfMatch(), b.SplitPrimaryQty, b.ChildCodeA, b.ChildCodeB, ct).ConfigureAwait(false);
            return TypedResults.Ok(new { items });
        }).WithName("SplitStockPackage").RequireIdempotency("inv.package.split").WithEntityVersion(true);

        g.MapGet("/handovers", async (VerpModulesService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListHandoversAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListProductionHandovers");
        g.MapPost("/handovers", async (HttpContext http, VerpModulesService h, CreateHandoverRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateHandoverAsync(b.HandoverNo, b.ProductionOrderNo, b.FromStepCode, b.ToStepCode, b.ItemCode, b.HandoverQty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateProductionHandover").RequireIdempotency("mfg.handover.create").WithEntityVersion();
        g.MapPost("/handovers/{id:guid}/accept", async (HttpContext http, VerpModulesService h, Guid id, AcceptHandoverRequest b, CancellationToken ct) =>
        {
            var r = await h.AcceptHandoverAsync(id, http.Request.RequireIfMatch(), b.AcceptedQty, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("AcceptProductionHandover").RequireIdempotency("mfg.handover.accept").WithEntityVersion(true);

        g.MapGet("/cost-calcs", async (VerpModulesService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListCostCalcsAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListProductCostCalcs");
        g.MapPost("/cost-calcs", async (HttpContext http, VerpModulesService h, CalcProductCostRequest b, CancellationToken ct) =>
        {
            var r = await h.CalculateProductCostAsync(b.CalcNo, b.PeriodYm, b.ItemCode, b.OutputQty, b.MaterialCost, b.LaborCost, b.OverheadCost, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CalculateProductCost").RequireIdempotency("fin.cost_calc.create").WithEntityVersion();

        g.MapGet("/clearings", async (VerpModulesService h, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListClearingsAsync(PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListInvoiceClearings");
        g.MapPost("/clearings", async (HttpContext http, VerpModulesService h, CreateClearingRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateInvoiceClearingAsync(b.ClearingNo, b.PartyCode, b.ArInvoiceRef, b.ApInvoiceRef, b.CurrencyCode, b.ClearingAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateInvoiceClearing").RequireIdempotency("fin.clearing.create").WithEntityVersion();

        g.MapGet("/attendance", async (VerpModulesService h, string? periodYm, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListAttendanceAsync(periodYm, PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListAttendanceSummary");
        g.MapPost("/attendance", async (HttpContext http, VerpModulesService h, RecordAttendanceRequest b, CancellationToken ct) =>
        {
            var r = await h.RecordAttendanceSummaryAsync(b.EmployeeCode, b.PeriodYm, b.StandardWorkDays, b.ActualWorkDays, b.OvertimeHours, b.PaidLeaveDays, b.UnpaidLeaveDays, b.SickLeaveDays, b.MissingPunchCount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RecordAttendanceSummary").RequireIdempotency("hrm.attendance.record").WithEntityVersion();
        g.MapPost("/attendance/{id:guid}/approve", async (HttpContext http, VerpModulesService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveAttendanceAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveAttendanceSummary").RequireIdempotency("hrm.attendance.approve").WithEntityVersion(true);

        g.MapGet("/f3p", async (VerpModulesService h, string? periodYm, int? limit, string? cursor, string? q, CancellationToken ct) =>
            TypedResults.Ok(await h.ListF3PAsync(periodYm, PageRequest.Create(limit, cursor, q), ct).ConfigureAwait(false))).WithName("ListPayroll3P");
        g.MapPost("/f3p", async (HttpContext http, VerpModulesService h, CalcF3PRequest b, CancellationToken ct) =>
        {
            var r = await h.CalculateF3PSheetAsync(b.SheetNo, b.PeriodYm, b.EmployeeCode, b.P3Group, b.P1Salary, b.P2Salary, b.Param1, b.Param2, b.Param3, b.Param4, b.PnlClosed, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CalculatePayroll3P").RequireIdempotency("pay.f3p.calc").WithEntityVersion();
        g.MapPost("/f3p/{id:guid}/approve", async (HttpContext http, VerpModulesService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveF3PSheetAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApprovePayroll3P").RequireIdempotency("pay.f3p.approve").WithEntityVersion(true);

        return company;
    }
}
