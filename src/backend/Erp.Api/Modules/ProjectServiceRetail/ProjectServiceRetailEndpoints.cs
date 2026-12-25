using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.ProjectServiceRetail.Application;

namespace Erp.Api.Modules.ProjectServiceRetail;

public sealed record CreateProjectRequest(string ProjectCode, string Name, string BillingModel, string BaselineBudget, string RetentionPercent);
public sealed record CreateServiceTicketRequest(string TicketNo, string InstalledAssetCode, string EntitlementKind, string Severity, int SlaMinutes, string BillableAmount);
public sealed record OpenShiftRequest(string StoreCode, string RegisterCode, string ShiftNo, string OpeningFloat);
public sealed record RecordPosSaleRequest(Guid ShiftId, string ReceiptNo, string? OfflineSyncKey, string AmountDue, string TenderTotal);
public sealed record RefundPosSaleRequest(string RefundAmount);
public sealed record ReconcileShiftRequest(string CountedCash);

[Capability("PRJ-01"), Capability("SVC-02"), Capability("RET-01")]
public static class ProjectServiceRetailEndpoints
{
    public static RouteGroupBuilder MapCompanyProjectServiceRetail(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/prj-svc-ret").WithTags("ProjectServiceRetail");
        g.MapGet("/projects", async (ProjectServiceRetailService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListProjectsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListProjects");
        g.MapPost("/projects", async (HttpContext http, ProjectServiceRetailService h, CreateProjectRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateProjectAsync(b.ProjectCode, b.Name, b.BillingModel, b.BaselineBudget, b.RetentionPercent, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateProject").RequireIdempotency("prj.project.create").WithEntityVersion();
        g.MapPost("/projects/{id:guid}/approve-baseline", async (HttpContext http, ProjectServiceRetailService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveProjectBaselineAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveProjectBaseline").RequireIdempotency("prj.baseline.approve").WithEntityVersion(true);

        g.MapGet("/service-tickets", async (ProjectServiceRetailService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListTicketsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListServiceTickets");
        g.MapPost("/service-tickets", async (HttpContext http, ProjectServiceRetailService h, CreateServiceTicketRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateTicketAsync(b.TicketNo, b.InstalledAssetCode, b.EntitlementKind, b.Severity, b.SlaMinutes, b.BillableAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateServiceTicket").RequireIdempotency("svc.ticket.create").WithEntityVersion();

        g.MapGet("/pos/shifts", async (ProjectServiceRetailService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListShiftsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPosShifts");
        g.MapPost("/pos/shifts", async (HttpContext http, ProjectServiceRetailService h, OpenShiftRequest b, CancellationToken ct) =>
        {
            var r = await h.OpenShiftAsync(b.StoreCode, b.RegisterCode, b.ShiftNo, b.OpeningFloat, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("OpenPosShift").RequireIdempotency("ret.shift.open").WithEntityVersion();
        g.MapPost("/pos/shifts/{id:guid}/reconcile", async (HttpContext http, ProjectServiceRetailService h, Guid id, ReconcileShiftRequest b, CancellationToken ct) =>
        {
            var r = await h.ReconcileShiftAsync(id, http.Request.RequireIfMatch(), b.CountedCash, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ReconcilePosShift").RequireIdempotency("ret.shift.reconcile").WithEntityVersion(true);

        g.MapPost("/pos/sales", async (HttpContext http, ProjectServiceRetailService h, RecordPosSaleRequest b, CancellationToken ct) =>
        {
            var r = await h.RecordPosSaleAsync(b.ShiftId, b.ReceiptNo, b.OfflineSyncKey, b.AmountDue, b.TenderTotal, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RecordPosSale").RequireIdempotency("ret.sale.create").WithEntityVersion();
        g.MapPost("/pos/sales/{id:guid}/refund", async (HttpContext http, ProjectServiceRetailService h, Guid id, RefundPosSaleRequest b, CancellationToken ct) =>
        {
            var r = await h.RefundPosSaleAsync(id, http.Request.RequireIfMatch(), b.RefundAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("RefundPosSale").RequireIdempotency("ret.sale.refund").WithEntityVersion(true);
        return company;
    }
}
