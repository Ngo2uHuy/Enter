using Erp.Core.Modules.Treasury.Application;

namespace Erp.Core.Modules.Treasury.Contracts;

internal sealed class CasStoreStub : ITreasuryStore
{
    private readonly Dictionary<Guid, CashPaymentDto> _p = [];
    private readonly Dictionary<Guid, BankStatementLineDto> _s = [];
    public Dictionary<Guid, ApInvoicePaymentEligibility> ApInvoices { get; } = [];
    public int PaymentWrites { get; private set; }
    public Task<IReadOnlyList<CashAccountDto>> ListAccountsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CashAccountDto>>([]);
    public Task<CashAccountDto?> GetAccountAsync(Guid id, CancellationToken ct) => Task.FromResult<CashAccountDto?>(null);
    public Task InsertAccountAsync(CashAccountDto a, CancellationToken ct) => Task.CompletedTask;
    public Task UpdateAccountAsync(CashAccountDto a, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<CashPaymentDto>> ListPaymentsAsync(string? st, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CashPaymentDto>>(_p.Values.ToList());
    public Task<CashPaymentDto?> GetPaymentAsync(Guid id, CancellationToken ct) => Task.FromResult(_p.GetValueOrDefault(id));
    public Task<ApInvoicePaymentEligibility?> GetApInvoiceForPaymentAsync(Guid id, Guid? excludePaymentId, CancellationToken ct)
    {
        if (!ApInvoices.TryGetValue(id, out var inv)) return Task.FromResult<ApInvoicePaymentEligibility?>(null);
        var reserved = _p.Values
            .Where(p => p.ApInvoiceId == id && p.State is "draft" or "approved" && p.Id != excludePaymentId)
            .Sum(p => decimal.Parse(p.Amount, System.Globalization.CultureInfo.InvariantCulture));
        return Task.FromResult<ApInvoicePaymentEligibility?>(inv with { ReservedAmount = reserved });
    }
    public Task ReduceApInvoiceOpenAmountAsync(Guid id, decimal amount, CancellationToken ct)
    {
        if (!ApInvoices.TryGetValue(id, out var inv) || inv.OpenAmount < amount)
            throw new Erp.BuildingBlocks.Errors.ErpException(new Erp.BuildingBlocks.Errors.ErpError("cas.payment.invoice_amount_exceeded", Erp.BuildingBlocks.Errors.ErrorKind.Conflict, "Insufficient open amount."));
        ApInvoices[id] = inv with { OpenAmount = inv.OpenAmount - amount };
        return Task.CompletedTask;
    }
    public Task InsertPaymentAsync(CashPaymentDto p, decimal a, CancellationToken ct) { PaymentWrites++; _p[p.Id] = p; return Task.CompletedTask; }
    public Task UpdatePaymentAsync(CashPaymentDto p, CancellationToken ct) { PaymentWrites++; _p[p.Id] = p with { Version = p.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<CashTransferDto>> ListTransfersAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CashTransferDto>>([]);
    public Task<CashTransferDto?> GetTransferAsync(Guid id, CancellationToken ct) => Task.FromResult<CashTransferDto?>(null);
    public Task InsertTransferAsync(CashTransferDto t, decimal a, decimal f, CancellationToken ct) => Task.CompletedTask;
    public Task UpdateTransferAsync(CashTransferDto t, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<BankStatementLineDto>> ListStatementLinesAsync(Guid? c, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<BankStatementLineDto>>(_s.Values.ToList());
    public Task<BankStatementLineDto?> GetStatementLineAsync(Guid id, CancellationToken ct) => Task.FromResult(_s.GetValueOrDefault(id));
    public Task InsertStatementLineAsync(BankStatementLineDto l, decimal a, CancellationToken ct) { _s[l.Id] = l; return Task.CompletedTask; }
    public Task UpdateStatementLineAsync(BankStatementLineDto l, Guid? r, CancellationToken ct) { _s[l.Id] = l with { Version = l.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<PaymentBatchExportDto>> ListBatchExportsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PaymentBatchExportDto>>([]);
    public Task InsertBatchExportAsync(PaymentBatchExportDto b, decimal t, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<BankLoanDto>> ListLoansAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<BankLoanDto>>([]);
    public Task<BankLoanDto?> GetLoanAsync(Guid id, CancellationToken ct) => Task.FromResult<BankLoanDto?>(null);
    public Task InsertLoanAsync(BankLoanDto l, decimal p, decimal r, CancellationToken ct) => Task.CompletedTask;
    public Task UpdateLoanAsync(BankLoanDto l, decimal o, CancellationToken ct) => Task.CompletedTask;
}
