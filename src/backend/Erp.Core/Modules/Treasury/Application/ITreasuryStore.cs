using Erp.Core.Modules.Treasury.Contracts;

namespace Erp.Core.Modules.Treasury.Application;

public interface ITreasuryStore
{
    Task<IReadOnlyList<CashAccountDto>> ListAccountsAsync(int limit, CancellationToken ct);
    Task<CashAccountDto?> GetAccountAsync(Guid id, CancellationToken ct);
    Task InsertAccountAsync(CashAccountDto a, CancellationToken ct);
    Task UpdateAccountAsync(CashAccountDto a, CancellationToken ct);
    Task<IReadOnlyList<CashPaymentDto>> ListPaymentsAsync(string? state, int limit, CancellationToken ct);
    Task<CashPaymentDto?> GetPaymentAsync(Guid id, CancellationToken ct);
    // Locks match sources before the scoped invoice, retaining both until transaction completion, and computes reserved amount across other pending payments.
    Task<ApInvoicePaymentEligibility?> GetApInvoiceForPaymentAsync(Guid apInvoiceId, Guid? excludePaymentId, CancellationToken ct);
    Task ReduceApInvoiceOpenAmountAsync(Guid apInvoiceId, decimal amount, CancellationToken ct);
    Task InsertPaymentAsync(CashPaymentDto p, decimal amt, CancellationToken ct);
    Task UpdatePaymentAsync(CashPaymentDto p, CancellationToken ct);
    Task<IReadOnlyList<CashTransferDto>> ListTransfersAsync(int limit, CancellationToken ct);
    Task<CashTransferDto?> GetTransferAsync(Guid id, CancellationToken ct);
    Task InsertTransferAsync(CashTransferDto t, decimal amt, decimal fee, CancellationToken ct);
    Task UpdateTransferAsync(CashTransferDto t, CancellationToken ct);
    Task<IReadOnlyList<BankStatementLineDto>> ListStatementLinesAsync(Guid? cashAccountId, int limit, CancellationToken ct);
    Task<BankStatementLineDto?> GetStatementLineAsync(Guid id, CancellationToken ct);
    Task InsertStatementLineAsync(BankStatementLineDto l, decimal amt, CancellationToken ct);
    Task UpdateStatementLineAsync(BankStatementLineDto l, Guid? reconciledBy, CancellationToken ct);
    Task<IReadOnlyList<PaymentBatchExportDto>> ListBatchExportsAsync(int limit, CancellationToken ct);
    Task InsertBatchExportAsync(PaymentBatchExportDto b, decimal total, CancellationToken ct);
    Task<IReadOnlyList<BankLoanDto>> ListLoansAsync(int limit, CancellationToken ct);
    Task<BankLoanDto?> GetLoanAsync(Guid id, CancellationToken ct);
    Task InsertLoanAsync(BankLoanDto l, decimal principal, decimal rate, CancellationToken ct);
    Task UpdateLoanAsync(BankLoanDto l, decimal outstanding, CancellationToken ct);
}

public sealed record ApInvoicePaymentEligibility(Guid LedgerId, Guid PartyId, string CurrencyCode,
    string State, Guid? JournalId, bool IsHeld, decimal OpenAmount, bool MatchReady, decimal ReservedAmount = 0m)
{
    public decimal AvailableAmount => OpenAmount - ReservedAmount;
}
