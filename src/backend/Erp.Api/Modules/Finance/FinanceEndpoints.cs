using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application;
using Erp.Core.Modules.Finance.Application.ApproveJournal;
using Erp.Core.Modules.Finance.Application.CancelJournal;
using Erp.Core.Modules.Finance.Application.CreateManualJournal;
using Erp.Core.Modules.Finance.Application.GetJournal;
using Erp.Core.Modules.Finance.Application.GetTrialBalance;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Application.PostJournal;
using Erp.Core.Modules.Finance.Application.ReverseJournal;
using Erp.Core.Modules.Finance.Application.SubmitJournal;
using Erp.Core.Modules.Finance.Application.UpdateManualJournal;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Erp.Api.Modules.Finance;

/// <summary>
/// FIN-03 bút toán thủ công (draft → submit → approve → post), FIN-06 đảo bút toán, FIN-07 bảng cân đối phát sinh.
/// Endpoint chỉ map HTTP ↔ command; quyền, SoD, transaction và idempotency nằm trong handler/filter.
/// </summary>
[Capability("FIN-03")]
[Capability("FIN-06")]
[Capability("FIN-07")]
public static class FinanceEndpoints
{
    private const int DefaultLimit = 50;

    public static RouteGroupBuilder MapFinanceEndpoints(this RouteGroupBuilder company)
    {
        ArgumentNullException.ThrowIfNull(company);
        var journals = company.MapGroup("/finance/journals").WithTags("Finance");

        journals.MapGet("/", async (GetJournalHandler handler, string? state, DateOnly? fromDate, DateOnly? toDate, string? cursor, int? limit, Guid? ledgerId, Guid? accountId, CancellationToken ct) =>
            {
                var page = await handler.ListAsync(new JournalListQuery(state, fromDate, toDate, cursor, limit ?? DefaultLimit, ledgerId, accountId), ct).ConfigureAwait(false);
                return TypedResults.Ok(new PageResponse<JournalSummaryResponse>(
                    page.Items.Select(j => new JournalSummaryResponse(j.Id, j.PostingDate, j.JournalType, j.State, j.DocumentNumber, j.Description, Erp.BuildingBlocks.Numerics.DecimalText.Format(j.TotalDebit), j.Version, j.CreatedAt)).ToList(),
                    page.NextCursor));
            })
            .WithName("ListJournals")
            .WithStandardProblems();

        journals.MapGet("/{journalId:guid}", async (HttpContext http, GetJournalHandler handler, Guid journalId, CancellationToken ct) =>
            {
                var view = await handler.GetAsync(journalId, ct).ConfigureAwait(false);
                http.Response.SetETag(view.Version);
                return TypedResults.Ok(JournalResponse.From(view));
            })
            .WithName("GetJournal")
            .WithEntityVersion()
            .WithStandardProblems();

        journals.MapPost("/", async (HttpContext http, CreateManualJournalHandler handler, CreateJournalRequest body, CancellationToken ct) =>
            {
                ArgumentNullException.ThrowIfNull(body);
                var result = await handler.HandleAsync(
                    new CreateManualJournalCommand(body.LedgerId, body.PostingDate, body.Description, body.Reference, body.PolicyVersion, FinanceRequestMapper.ToPostingLines(body.Lines)),
                    ct).ConfigureAwait(false);
                http.Response.SetETag(result.Version);
                return TypedResults.Created($"{http.Request.Path.Value!.TrimEnd('/')}/{result.JournalId}", JournalCommandResponse.From(result));
            })
            .RequireIdempotency("finance.journal.create")
            .WithName("CreateManualJournal")
            .WithEntityVersion()
            .WithStandardProblems();

        journals.MapPut("/{journalId:guid}", async (HttpContext http, UpdateManualJournalHandler handler, Guid journalId, UpdateJournalRequest body, CancellationToken ct) =>
            {
                ArgumentNullException.ThrowIfNull(body);
                var result = await handler.HandleAsync(
                    new UpdateManualJournalCommand(journalId, http.Request.RequireIfMatch(), body.Description, body.Reference, FinanceRequestMapper.ToPostingLines(body.Lines)),
                    ct).ConfigureAwait(false);
                return Command(http, result);
            })
            .RequireIdempotency("finance.journal.update")
            .WithName("UpdateManualJournal")
            .WithEntityVersion(requiresIfMatch: true)
            .WithStandardProblems();

        journals.MapPost("/{journalId:guid}/submit", async (HttpContext http, SubmitJournalHandler handler, Guid journalId, CancellationToken ct) =>
                Command(http, await handler.HandleAsync(new SubmitJournalCommand(journalId, http.Request.RequireIfMatch()), ct).ConfigureAwait(false)))
            .RequireIdempotency("finance.journal.submit")
            .WithName("SubmitJournal")
            .WithEntityVersion(requiresIfMatch: true)
            .WithStandardProblems();

        journals.MapPost("/{journalId:guid}/approve", async (HttpContext http, ApproveJournalHandler handler, Guid journalId, CancellationToken ct) =>
                Command(http, await handler.HandleAsync(new ApproveJournalCommand(journalId, http.Request.RequireIfMatch()), ct).ConfigureAwait(false)))
            .RequireIdempotency("finance.journal.approve")
            .WithName("ApproveJournal")
            .WithEntityVersion(requiresIfMatch: true)
            .WithStandardProblems();

        journals.MapPost("/{journalId:guid}/reject", async (HttpContext http, RejectJournalHandler handler, Guid journalId, ReasonRequest body, CancellationToken ct) =>
                Command(http, await handler.HandleAsync(new RejectJournalCommand(journalId, http.Request.RequireIfMatch(), body?.Reason ?? string.Empty), ct).ConfigureAwait(false)))
            .RequireIdempotency("finance.journal.reject")
            .WithName("RejectJournal")
            .WithEntityVersion(requiresIfMatch: true)
            .WithStandardProblems();

        journals.MapPost("/{journalId:guid}/cancel", async (HttpContext http, CancelJournalHandler handler, Guid journalId, ReasonRequest body, CancellationToken ct) =>
                Command(http, await handler.HandleAsync(new CancelJournalCommand(journalId, http.Request.RequireIfMatch(), body?.Reason ?? string.Empty), ct).ConfigureAwait(false)))
            .RequireIdempotency("finance.journal.cancel")
            .WithName("CancelJournal")
            .WithEntityVersion(requiresIfMatch: true)
            .WithStandardProblems();

        journals.MapPost("/{journalId:guid}/post", async (HttpContext http, PostJournalHandler handler, Guid journalId, CancellationToken ct) =>
                Command(http, await handler.HandleAsync(new PostJournalCommand(journalId, http.Request.RequireIfMatch()), ct).ConfigureAwait(false)))
            .RequireIdempotency("finance.journal.post")
            .WithName("PostJournal")
            .WithEntityVersion(requiresIfMatch: true)
            .WithStandardProblems();

        journals.MapPost("/{journalId:guid}/reversals", async (HttpContext http, ReverseJournalHandler handler, Guid journalId, ReverseJournalRequest body, CancellationToken ct) =>
            {
                ArgumentNullException.ThrowIfNull(body);
                var result = await handler.HandleAsync(new ReverseJournalCommand(journalId, body.PostingDate, body.Reason), ct).ConfigureAwait(false);
                http.Response.SetETag(result.Version);
                var basePath = http.Request.Path.Value![..http.Request.Path.Value!.LastIndexOf("/journals/", StringComparison.Ordinal)];
                return TypedResults.Created($"{basePath}/journals/{result.JournalId}", JournalCommandResponse.From(result));
            })
            .RequireIdempotency("finance.journal.reverse")
            .WithName("ReverseJournal")
            .WithEntityVersion()
            .WithStandardProblems();

        company.MapGet("/finance/trial-balance", async (GetTrialBalanceHandler handler, Guid ledgerId, DateOnly fromDate, DateOnly toDate, string? cursor, int? limit, CancellationToken ct) =>
                TypedResults.Ok(TrialBalanceResponse.From(
                    await handler.HandleAsync(new TrialBalanceQuery(ledgerId, fromDate, toDate, cursor, limit ?? 500), ct).ConfigureAwait(false))))
            .WithTags("Finance")
            .WithName("GetTrialBalance")
            .WithStandardProblems();

        return company;
    }

    private static Ok<JournalCommandResponse> Command(HttpContext http, JournalCommandResult result)
    {
        http.Response.SetETag(result.Version);
        return TypedResults.Ok(JournalCommandResponse.From(result));
    }

    private static RouteHandlerBuilder WithStandardProblems(this RouteHandlerBuilder builder) => builder
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status412PreconditionFailed)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
        .ProducesProblem(StatusCodes.Status428PreconditionRequired)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);
}
