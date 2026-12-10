using Erp.Api.Http;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application;
using Erp.Core.Modules.Finance.Contracts;

namespace Erp.Api.Modules.Finance;

public sealed record CreateMappingRequest(string EventType, string RegimeId, string DebitRole, string CreditRole, string? TaxRole, string Description);
public sealed record CreateRecurringRequest(string Code, string Name, Guid LedgerId, string Frequency, bool AutoReverseNextPeriod, DateOnly NextRunDate, string LinesJson, string PolicyVersion);
public sealed record ProposeCashflowRequest(Guid LedgerId, string Method);
public sealed record PreviewFxRevalRequest(Guid LedgerId, Guid FiscalPeriodId, DateOnly RevalDate, string CurrencyCode, string ClosingBuyRate, string ClosingSellRate, string PostingMode, IReadOnlyList<FxItemRequest> Items);
public sealed record FxItemRequest(string AccountCode, bool IsAsset, string ForeignBalance, string CarryingFunctionalAmount);

[Capability("FIN-04")]
[Capability("FIN-05")]
[Capability("FIN-08")]
[Capability("FIN-09")]
public static class FinanceExtendedEndpoints
{
    public static RouteGroupBuilder MapFinanceOperations(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/finance").WithTags("Finance");
        g.MapGet("/posting-mappings", async (FinanceOperationsService h, string? regimeId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListMappingsAsync(regimeId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPostingMappings");
        g.MapPost("/posting-mappings", async (HttpContext http, FinanceOperationsService h, CreateMappingRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateMappingAsync(b.EventType, b.RegimeId, b.DebitRole, b.CreditRole, b.TaxRole, b.Description, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreatePostingMapping").RequireIdempotency("fin.mapping.create").WithEntityVersion();
        g.MapPost("/posting-mappings/{id:guid}/approve", async (HttpContext http, FinanceOperationsService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveMappingAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApprovePostingMapping").RequireIdempotency("fin.mapping.approve").WithEntityVersion(true);

        g.MapGet("/recurring", async (FinanceOperationsService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListRecurringAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListRecurringTemplates");
        g.MapPost("/recurring", async (HttpContext http, FinanceOperationsService h, CreateRecurringRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateRecurringAsync(b.Code, b.Name, b.LedgerId, b.Frequency, b.AutoReverseNextPeriod, b.NextRunDate, b.LinesJson, b.PolicyVersion, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateRecurringTemplate").RequireIdempotency("fin.recurring.create").WithEntityVersion();
        g.MapPost("/recurring/{id:guid}/approve", async (HttpContext http, FinanceOperationsService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveRecurringAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveRecurringTemplate").RequireIdempotency("fin.recurring.approve").WithEntityVersion(true);

        g.MapGet("/cashflow-policies", async (FinanceOperationsService h, Guid? ledgerId, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListCashflowPoliciesAsync(ledgerId, ct).ConfigureAwait(false) })).WithName("ListCashflowPolicies");
        g.MapPost("/cashflow-policies", async (HttpContext http, FinanceOperationsService h, ProposeCashflowRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.ProposeCashflowPolicyAsync(b.LedgerId, b.Method, ct).ConfigureAwait(false))).WithName("ProposeCashflowPolicy").RequireIdempotency("fin.cashflow.propose");

        g.MapGet("/fx-revaluations", async (FinanceOperationsService h, Guid? ledgerId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListFxRevalsAsync(ledgerId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListFxRevaluations");
        g.MapPost("/fx-revaluations/preview", async (HttpContext http, FinanceOperationsService h, PreviewFxRevalRequest b, CancellationToken ct) =>
        {
            var items = (b.Items ?? []).Select(x => new FxMonetaryItem(x.AccountCode, x.IsAsset, DecimalText.TryParse(x.ForeignBalance, 8, 20, out var fb) ? fb : 0m, DecimalText.TryParse(x.CarryingFunctionalAmount, 8, 20, out var cf) ? cf : 0m)).ToList();
            var r = await h.PreviewFxRevalAsync(b.LedgerId, b.FiscalPeriodId, b.RevalDate, b.CurrencyCode, b.ClosingBuyRate, b.ClosingSellRate, b.PostingMode, items, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("PreviewFxRevaluation").RequireIdempotency("fin.fx_reval.preview").WithEntityVersion();
        return company;
    }
}
