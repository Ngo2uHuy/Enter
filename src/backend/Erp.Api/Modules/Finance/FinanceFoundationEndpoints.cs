using Erp.Api.Http;
using Erp.Api.Security;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Modules.Finance;

public sealed record CreateLedgerRequest(string Code, string Name, string LedgerType, string AccountingStandard, string FunctionalCurrency);
public sealed record CreateDimensionTypeRequest(string Code, string Name);
public sealed record CreateDimensionValueRequest(Guid DimensionTypeId, string Code, string Name);
public sealed record CreateFiscalPeriodRequest(Guid LedgerId, int FiscalYear, int PeriodNo, DateOnly StartDate, DateOnly EndDate);
public sealed record RequestReopenApiRequest(string Reason);

[Capability("FIN-01")]
[Capability("FIN-02")]
public static class FinanceFoundationEndpoints
{
    public static RouteGroupBuilder MapFinanceFoundation(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/finance").WithTags("Finance");
        g.MapGet("/ledgers", async (LedgerAdministration h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListLedgersAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListLedgers");
        g.MapPost("/ledgers", async (HttpContext http, LedgerAdministration h, CreateLedgerRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateLedgerAsync(new(b.Code, b.Name, b.LedgerType, b.AccountingStandard, b.FunctionalCurrency), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateLedger").RequireIdempotency("fin.ledger.create").WithEntityVersion();
        g.MapGet("/dimensions/types", async (LedgerAdministration h, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListDimensionTypesAsync(ct).ConfigureAwait(false) })).WithName("ListDimensionTypes");
        g.MapPost("/dimensions/types", async (HttpContext http, LedgerAdministration h, CreateDimensionTypeRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateDimensionTypeAsync(b.Code, b.Name, ct).ConfigureAwait(false))).WithName("CreateDimensionType").RequireIdempotency("fin.dimension_type.create");
        g.MapGet("/dimensions/values", async (LedgerAdministration h, Guid? typeId, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListDimensionValuesAsync(typeId, ct).ConfigureAwait(false) })).WithName("ListDimensionValues");
        g.MapPost("/dimensions/values", async (HttpContext http, LedgerAdministration h, CreateDimensionValueRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.CreateDimensionValueAsync(b.DimensionTypeId, b.Code, b.Name, ct).ConfigureAwait(false))).WithName("CreateDimensionValue").RequireIdempotency("fin.dimension_value.create");
        MapPeriods(g);
        return company;
    }

    private static void MapPeriods(RouteGroupBuilder g)
    {
        g.MapGet("/periods", async (FiscalPeriodAdministration h, Guid? ledgerId, int? fiscalYear, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPeriodsAsync(ledgerId, fiscalYear, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListFiscalPeriods");
        g.MapPost("/periods", async (HttpContext http, FiscalPeriodAdministration h, CreateFiscalPeriodRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePeriodAsync(new(b.LedgerId, b.FiscalYear, b.PeriodNo, b.StartDate, b.EndDate), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateFiscalPeriod").RequireIdempotency("fin.period.create").WithEntityVersion();
        g.MapPost("/periods/{periodId:guid}/subledgers/{subledger}/close", async (HttpContext http, FiscalPeriodAdministration h, Guid periodId, string subledger, CancellationToken ct) =>
        {
            var r = await h.CloseSubledgerAsync(periodId, subledger, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("CloseFiscalPeriodSubledger").RequireIdempotency("fin.period.close_subledger").WithEntityVersion();
        g.MapPost("/periods/{periodId:guid}/soft-close", async (HttpContext http, FiscalPeriodAdministration h, Guid periodId, CancellationToken ct) =>
        {
            var r = await h.SoftCloseAsync(periodId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("SoftCloseFiscalPeriod").RequireIdempotency("fin.period.soft_close").WithEntityVersion(true);
        g.MapPost("/periods/{periodId:guid}/hard-close", async (HttpContext http, FiscalPeriodAdministration h, Guid periodId, CancellationToken ct) =>
        {
            var r = await h.HardCloseAsync(periodId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("HardCloseFiscalPeriod").RequireIdempotency("fin.period.hard_close").WithEntityVersion(true);
        g.MapGet("/periods/reopen-requests", async (FiscalPeriodAdministration h, Guid? periodId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListReopenRequestsAsync(periodId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPeriodReopenRequests");
        g.MapPost("/periods/{periodId:guid}/reopen-requests", async (HttpContext http, FiscalPeriodAdministration h, Guid periodId, RequestReopenApiRequest b, CancellationToken ct) =>
        {
            var r = await h.RequestReopenAsync(new(periodId, b.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RequestFiscalPeriodReopen").RequireIdempotency("fin.period.reopen_request").WithEntityVersion();
        g.MapPost("/periods/reopen-requests/{requestId:guid}/approve", async (HttpContext http, FiscalPeriodAdministration h, Guid requestId, CancellationToken ct) =>
        {
            var sid = http.User.ToAuthenticatedPrincipal().SessionId ?? throw SessionErrors.Required();
            var r = await h.ApproveReopenAsync(requestId, http.Request.RequireIfMatch(), sid, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveFiscalPeriodReopen").RequireIdempotency("fin.period.reopen_approve").WithEntityVersion(true);
    }
}
