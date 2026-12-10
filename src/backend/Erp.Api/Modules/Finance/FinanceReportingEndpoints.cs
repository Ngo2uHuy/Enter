using Erp.Api.Http;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application;

namespace Erp.Api.Modules.Finance;

public sealed record GenerateStatutoryRequest(Guid LedgerId, string RegimeId, string ReportRole, int FiscalYear, DateOnly PeriodFrom, DateOnly PeriodTo, string PolicyVersion, string PayloadJson);
public sealed record PreviewClosingRequest(Guid LedgerId, Guid FiscalPeriodId, string ClosingKind, string NetResult);
public sealed record CreateInterbranchRequest(Guid SourceBranchId, Guid TargetBranchId, Guid LedgerId, DateOnly PostingDate, string TxKind, string Amount, string CurrencyCode);

[Capability("FIN-17")]
[Capability("FIN-18")]
[Capability("FIN-19")]
public static class FinanceReportingEndpoints
{
    public static RouteGroupBuilder MapFinanceReportingAndClose(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/finance").WithTags("Finance");
        g.MapGet("/statutory-reports", async (FinanceReportingAndCloseService h, string? regimeId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListStatutoryReportsAsync(regimeId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListStatutoryReports");
        g.MapPost("/statutory-reports", async (HttpContext http, FinanceReportingAndCloseService h, GenerateStatutoryRequest b, CancellationToken ct) =>
        {
            var r = await h.GenerateStatutoryReportAsync(b.LedgerId, b.RegimeId, b.ReportRole, b.FiscalYear, b.PeriodFrom, b.PeriodTo, b.PolicyVersion, b.PayloadJson, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("GenerateStatutoryReport").RequireIdempotency("fin.statutory.generate").WithEntityVersion();
        g.MapPost("/statutory-reports/{id:guid}/approve", async (HttpContext http, FinanceReportingAndCloseService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveStatutoryReportAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveStatutoryReport").RequireIdempotency("fin.statutory.approve").WithEntityVersion(true);

        g.MapGet("/closing-entries", async (FinanceReportingAndCloseService h, Guid? ledgerId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListClosingRunsAsync(ledgerId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListClosingEntries");
        g.MapPost("/closing-entries/preview", async (HttpContext http, FinanceReportingAndCloseService h, PreviewClosingRequest b, CancellationToken ct) =>
        {
            var net = DecimalText.TryParse(b.NetResult, 8, 20, out var v) ? v : 0m;
            var r = await h.PreviewClosingAsync(b.LedgerId, b.FiscalPeriodId, b.ClosingKind, net, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("PreviewClosingEntry").RequireIdempotency("fin.closing.preview").WithEntityVersion();

        g.MapGet("/interbranch", async (FinanceReportingAndCloseService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListInterbranchAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListInterbranch");
        g.MapPost("/interbranch", async (HttpContext http, FinanceReportingAndCloseService h, CreateInterbranchRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateInterbranchAsync(b.SourceBranchId, b.TargetBranchId, b.LedgerId, b.PostingDate, b.TxKind, b.Amount, b.CurrencyCode, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateInterbranch").RequireIdempotency("fin.interbranch.create").WithEntityVersion();
        g.MapPost("/interbranch/{id:guid}/reconcile", async (HttpContext http, FinanceReportingAndCloseService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ReconcileInterbranchAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ReconcileInterbranch").RequireIdempotency("fin.interbranch.reconcile").WithEntityVersion(true);
        return company;
    }
}
