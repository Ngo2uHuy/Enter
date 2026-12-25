using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.VerpGapClosure.Application;

namespace Erp.Api.Modules.VerpGapClosure;

public sealed record CreateMoldReq(string MoldCode, string MoldName, string WorkStepCode, int CavityCount, string CycleTimeSeconds, int ShotCount, int MaxShotCount);
public sealed record CreateSemiReq(string SemiCode, string SemiName, string ParentItemCode, string WorkStepCode, string LossRatePct);
public sealed record CreateMonthPlanReq(string PlanCode, string PeriodYm, string ItemCode, string TargetQty);
public sealed record CreateTurnShiftReq(DateOnly ScheduleDate, string ShiftCode, string LineCode, string WorkStepCode, string PlannedQty);
public sealed record CreateOutsourceTrackReq(string TrackNo, string OutsourceReqNo, string SupplierCode, string ItemCode, string IssuedMaterialQty, string ReceivedOutputQty, string ScrapQty);
public sealed record CreatePurityCalcReq(string CalcNo, string ItemCode, string LotNo, string RawQty, string StandardPurityPct, string ActualPurityPct);
public sealed record CreatePropertyReq(string PropertyCode, string PropertyName, string DataType, string? UnitLabel);
public sealed record CreateRotationReq(string PeriodYm, string WarehouseCode, string ItemCode, string AvgInventoryValue, string CogsPeriodValue);
public sealed record CreateMaterialCalcReq(string CalcNo, string PeriodYm, string ItemCode, string GrossRequiredQty, string OnHandQty, string OnOrderQty);
public sealed record CreateSupplierPriceReq(string SupplierCode, string ItemCode, string UomCode, string MinQty, string UnitPrice, string CurrencyCode, DateOnly ValidFrom, DateOnly? ValidTo);
public sealed record CreateSymbolReq(string SymbolCode, string SymbolName, string SymbolKind, string WorkUnitFactor, bool IsPaid);
public sealed record CreateDeptCalendarReq(string DepartmentCode, DateOnly CalendarDate, string DayKind, string? ShiftCode, string? Note);
public sealed record CreateBarcodeReq(string ConfigCode, string StandardKind, string Prefix, string PatternTemplate);
public sealed record CreateNotificationReq(string Title, string Body, string Severity, string? RefRoute);
public sealed record CreateGuideReq(string GuideCode, string ModuleCode, string Title, string ContentMd);

[Capability("MFG-04"), Capability("INV-07"), Capability("PUR-03"), Capability("HRM-04"), Capability("CFG-01"), Capability("DOC-04")]
public static class VerpGapClosureEndpoints
{
    public static RouteGroupBuilder MapCompanyVerpGapClosure(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/verp-gap").WithTags("VerpGapClosure");

        g.MapGet("/mfg/molds", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListMoldsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/mfg/molds", async (HttpContext h, VerpGapClosureService s, CreateMoldReq b, CancellationToken ct) =>
        {
            var r = await s.CreateMoldAsync(b.MoldCode, b.MoldName, b.WorkStepCode, b.CavityCount, b.CycleTimeSeconds, b.ShotCount, b.MaxShotCount, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.mold.create").WithEntityVersion();

        g.MapGet("/mfg/semis", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListSemisAsync(ct).ConfigureAwait(false)));
        g.MapPost("/mfg/semis", async (HttpContext h, VerpGapClosureService s, CreateSemiReq b, CancellationToken ct) =>
        {
            var r = await s.CreateSemiAsync(b.SemiCode, b.SemiName, b.ParentItemCode, b.WorkStepCode, b.LossRatePct, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.semi.create").WithEntityVersion();

        g.MapGet("/mfg/month-plans", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListMonthPlansAsync(ct).ConfigureAwait(false)));
        g.MapPost("/mfg/month-plans", async (HttpContext h, VerpGapClosureService s, CreateMonthPlanReq b, CancellationToken ct) =>
        {
            var r = await s.CreateMonthPlanAsync(b.PlanCode, b.PeriodYm, b.ItemCode, b.TargetQty, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.month_plan.create").WithEntityVersion();

        g.MapGet("/mfg/turn-shifts", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListTurnShiftsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/mfg/turn-shifts", async (HttpContext h, VerpGapClosureService s, CreateTurnShiftReq b, CancellationToken ct) =>
        {
            var r = await s.CreateTurnShiftAsync(b.ScheduleDate, b.ShiftCode, b.LineCode, b.WorkStepCode, b.PlannedQty, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.turn_shift.create").WithEntityVersion();

        g.MapGet("/mfg/outsource-tracks", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListOutsourceTracksAsync(ct).ConfigureAwait(false)));
        g.MapPost("/mfg/outsource-tracks", async (HttpContext h, VerpGapClosureService s, CreateOutsourceTrackReq b, CancellationToken ct) =>
        {
            var r = await s.CreateOutsourceTrackAsync(b.TrackNo, b.OutsourceReqNo, b.SupplierCode, b.ItemCode, b.IssuedMaterialQty, b.ReceivedOutputQty, b.ScrapQty, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.outsource_track.create").WithEntityVersion();

        g.MapGet("/inv/purity-calcs", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListPurityCalcsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/inv/purity-calcs", async (HttpContext h, VerpGapClosureService s, CreatePurityCalcReq b, CancellationToken ct) =>
        {
            var r = await s.CreatePurityCalcAsync(b.CalcNo, b.ItemCode, b.LotNo, b.RawQty, b.StandardPurityPct, b.ActualPurityPct, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.purity.create").WithEntityVersion();

        g.MapGet("/inv/properties", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListPropertiesAsync(ct).ConfigureAwait(false)));
        g.MapPost("/inv/properties", async (HttpContext h, VerpGapClosureService s, CreatePropertyReq b, CancellationToken ct) =>
        {
            var r = await s.CreatePropertyAsync(b.PropertyCode, b.PropertyName, b.DataType, b.UnitLabel, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.property.create").WithEntityVersion();

        g.MapGet("/inv/rotations", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListRotationsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/inv/rotations", async (HttpContext h, VerpGapClosureService s, CreateRotationReq b, CancellationToken ct) =>
        {
            var r = await s.ComputeRotationAsync(b.PeriodYm, b.WarehouseCode, b.ItemCode, b.AvgInventoryValue, b.CogsPeriodValue, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.rotation.create").WithEntityVersion();

        g.MapGet("/pur/material-calcs", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListMaterialCalcsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/pur/material-calcs", async (HttpContext h, VerpGapClosureService s, CreateMaterialCalcReq b, CancellationToken ct) =>
        {
            var r = await s.CreateMaterialCalcAsync(b.CalcNo, b.PeriodYm, b.ItemCode, b.GrossRequiredQty, b.OnHandQty, b.OnOrderQty, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.material_calc.create").WithEntityVersion();

        g.MapGet("/pur/supplier-prices", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListSupplierPricesAsync(ct).ConfigureAwait(false)));
        g.MapPost("/pur/supplier-prices", async (HttpContext h, VerpGapClosureService s, CreateSupplierPriceReq b, CancellationToken ct) =>
        {
            var r = await s.CreateSupplierPriceAsync(b.SupplierCode, b.ItemCode, b.UomCode, b.MinQty, b.UnitPrice, b.CurrencyCode, b.ValidFrom, b.ValidTo, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.supplier_price.create").WithEntityVersion();

        g.MapGet("/hrm/symbols", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListSymbolsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/hrm/symbols", async (HttpContext h, VerpGapClosureService s, CreateSymbolReq b, CancellationToken ct) =>
        {
            var r = await s.CreateSymbolAsync(b.SymbolCode, b.SymbolName, b.SymbolKind, b.WorkUnitFactor, b.IsPaid, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.symbol.create").WithEntityVersion();

        g.MapGet("/hrm/dept-calendars", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListDeptCalendarsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/hrm/dept-calendars", async (HttpContext h, VerpGapClosureService s, CreateDeptCalendarReq b, CancellationToken ct) =>
        {
            var r = await s.CreateDeptCalendarAsync(b.DepartmentCode, b.CalendarDate, b.DayKind, b.ShiftCode, b.Note, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.dept_cal.create").WithEntityVersion();

        g.MapGet("/cfg/barcodes", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListBarcodeConfigsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/cfg/barcodes", async (HttpContext h, VerpGapClosureService s, CreateBarcodeReq b, CancellationToken ct) =>
        {
            var r = await s.CreateBarcodeConfigAsync(b.ConfigCode, b.StandardKind, b.Prefix, b.PatternTemplate, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.barcode.create").WithEntityVersion();

        g.MapGet("/cfg/notifications", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListNotificationsAsync(ct).ConfigureAwait(false)));
        g.MapPost("/cfg/notifications", async (HttpContext h, VerpGapClosureService s, CreateNotificationReq b, CancellationToken ct) =>
        {
            var r = await s.CreateNotificationAsync(b.Title, b.Body, b.Severity, b.RefRoute, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.notify.create").WithEntityVersion();

        g.MapPost("/cfg/notifications/{id:guid}/read", async (HttpContext h, VerpGapClosureService s, Guid id, CancellationToken ct) =>
        {
            var r = await s.MarkNotificationReadAsync(id, h.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).RequireIdempotency("verp_gap.notify.read").WithEntityVersion(true);

        g.MapGet("/cfg/guides", async (VerpGapClosureService s, CancellationToken ct) => TypedResults.Ok(await s.ListGuidesAsync(ct).ConfigureAwait(false)));
        g.MapPost("/cfg/guides", async (HttpContext h, VerpGapClosureService s, CreateGuideReq b, CancellationToken ct) =>
        {
            var r = await s.CreateGuideAsync(b.GuideCode, b.ModuleCode, b.Title, b.ContentMd, ct).ConfigureAwait(false);
            h.Response.SetETag(r.Version); return TypedResults.Created($"{h.Request.Path}/{r.Id:D}", r);
        }).RequireIdempotency("verp_gap.guide.create").WithEntityVersion();

        return company;
    }
}
