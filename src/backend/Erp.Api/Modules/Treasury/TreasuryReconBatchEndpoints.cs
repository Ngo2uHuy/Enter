using Erp.Api.Http;
using Erp.Api.Security;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Treasury.Application;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Modules.Treasury;

[Capability("CAS-04")]
[Capability("CAS-05")]
[Capability("CAS-06")]
[Capability("CAS-11")]
internal static class TreasuryReconBatchEndpoints
{
    public static void Map(RouteGroupBuilder g)
    {
        g.MapGet("/statements", async (TreasuryReconService h, Guid? cashAccountId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListStatementsAsync(cashAccountId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListBankStatements");
        g.MapPost("/statements", async (HttpContext http, TreasuryReconService h, ImportStatementRequest b, CancellationToken ct) =>
            TypedResults.Created($"{http.Request.Path}", await h.ImportStatementLineAsync(b.CashAccountId, b.StatementDate, b.BankRef, b.Description, b.Amount, b.CurrencyCode, ct).ConfigureAwait(false)))
            .WithName("ImportBankStatement").RequireIdempotency("cas.statement.import");
        g.MapPost("/statements/{id:guid}/match", async (HttpContext http, TreasuryReconService h, Guid id, MatchStatementRequest b, CancellationToken ct) =>
        {
            var r = await h.MatchStatementLineAsync(id, http.Request.RequireIfMatch(), b.PaymentId, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("MatchBankStatement").RequireIdempotency("cas.recon.match").WithEntityVersion(true);

        g.MapGet("/payment-batches", async (TreasuryBatchAndLoanService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListBatchExportsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListPaymentBatches");
        g.MapPost("/payment-batches", async (HttpContext http, TreasuryBatchAndLoanService h, ExportBatchRequest b, CancellationToken ct) =>
        {
            var sid = http.User.ToAuthenticatedPrincipal().SessionId ?? throw SessionErrors.Required();
            var r = await h.ExportBankPaymentBatchAsync(b.CashAccountId, b.BankFormat, b.PaymentIds, b.CurrencyCode, sid, ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("ExportPaymentBatch").RequireIdempotency("cas.batch.export");

        g.MapGet("/loans", async (TreasuryBatchAndLoanService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListLoansAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListBankLoans");
        g.MapPost("/loans", async (HttpContext http, TreasuryBatchAndLoanService h, CreateLoanRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateLoanAsync(b.LedgerId, b.ContractNo, b.LenderName, b.PrincipalAmount, b.AnnualInterestRate, b.DayCountBasis, b.CurrencyCode, b.StartDate, b.MaturityDate, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateBankLoan").RequireIdempotency("cas.loan.create").WithEntityVersion();
    }
}
