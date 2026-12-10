using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Treasury.Application;

namespace Erp.Api.Modules.Treasury;

public sealed record CreateCashAccountRequest(string Code, string Name, string AccountKind, string? BankName, string? AccountNumber, string CurrencyCode, Guid GlAccountId, Guid? AuthorizedSignerId);
public sealed record CreateCashPaymentRequest(Guid LedgerId, Guid CashAccountId, string Direction, DateOnly PaymentDate, Guid? PartyId, Guid? ApInvoiceId, string CurrencyCode, string Amount, string BeneficiarySnapshot, string Purpose);
public sealed record ImportStatementRequest(Guid CashAccountId, DateOnly StatementDate, string BankRef, string Description, string Amount, string CurrencyCode);
public sealed record MatchStatementRequest(Guid PaymentId);
public sealed record ExportBatchRequest(Guid CashAccountId, string BankFormat, IReadOnlyList<Guid> PaymentIds, string CurrencyCode);
public sealed record CreateLoanRequest(Guid LedgerId, string ContractNo, string LenderName, string PrincipalAmount, string AnnualInterestRate, int DayCountBasis, string CurrencyCode, DateOnly StartDate, DateOnly MaturityDate);

[Capability("CAS-01")]
[Capability("CAS-02")]
[Capability("CAS-03")]
public static class TreasuryEndpoints
{
    public static RouteGroupBuilder MapCompanyTreasury(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/cash").WithTags("Treasury");
        g.MapGet("/accounts", async (TreasuryAccountService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAccountsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCashAccounts");
        g.MapPost("/accounts", async (HttpContext http, TreasuryAccountService h, CreateCashAccountRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAccountAsync(b.Code, b.Name, b.AccountKind, b.BankName, b.AccountNumber, b.CurrencyCode, b.GlAccountId, b.AuthorizedSignerId, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateCashAccount").RequireIdempotency("cas.account.create").WithEntityVersion();
        g.MapGet("/transfers", async (TreasuryAccountService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListTransfersAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCashTransfers");
        g.MapGet("/payments", async (TreasuryPaymentService h, string? state, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPaymentsAsync(state, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCashPayments");
        g.MapPost("/payments", async (HttpContext http, TreasuryPaymentService h, CreateCashPaymentRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePaymentAsync(b.LedgerId, b.CashAccountId, b.Direction, b.PaymentDate, b.PartyId, b.ApInvoiceId, b.CurrencyCode, b.Amount, b.BeneficiarySnapshot, b.Purpose, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateCashPayment").RequireIdempotency("cas.payment.create").WithEntityVersion();
        g.MapPost("/payments/{id:guid}/approve", async (HttpContext http, TreasuryPaymentService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApprovePaymentAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveCashPayment").RequireIdempotency("cas.payment.approve").WithEntityVersion(true);
        g.MapPost("/payments/{id:guid}/release", async (HttpContext http, TreasuryPaymentService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ReleasePaymentAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ReleaseCashPayment").RequireIdempotency("cas.payment.release").WithEntityVersion(true);
        TreasuryReconBatchEndpoints.Map(g);
        return company;
    }
}
