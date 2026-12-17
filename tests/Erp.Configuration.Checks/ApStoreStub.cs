using Erp.Core.Modules.Payables.Application;

namespace Erp.Core.Modules.Payables.Contracts;

internal sealed class ApStoreStub : IApStore
{
    private readonly Dictionary<Guid, SupplierInvoiceDto> _i = [];
    private readonly Dictionary<Guid, EmployeeAdvanceDto> _a = [];
    public bool HasOverdue { get; set; }
    public Task<IReadOnlyList<SupplierInvoiceDto>> ListInvoicesAsync(Guid? p, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SupplierInvoiceDto>>(_i.Values.ToList());
    public Task<SupplierInvoiceDto?> GetInvoiceAsync(Guid id, CancellationToken ct) => Task.FromResult(_i.GetValueOrDefault(id));
    public Task LockInvoiceSourcesAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
    public Task ClearInvoiceMatchesAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
    public Task<SupplierInvoiceDto?> LockInvoiceAsync(Guid id, CancellationToken ct) => GetInvoiceAsync(id, ct);
    public Task<bool> IsInvoiceMatchReadyAsync(Guid id, CancellationToken ct) => Task.FromResult(_i.GetValueOrDefault(id)?.MatchReady ?? false);
    public Task InsertInvoiceLinesAsync(Guid id, IReadOnlyList<SupplierInvoiceLineDto> lines, CancellationToken ct) { _i[id] = _i[id] with { Lines = lines }; return Task.CompletedTask; }
    public Task InsertInvoiceAsync(SupplierInvoiceDto i, decimal s, decimal t, decimal tot, decimal r, CancellationToken ct) { _i[i.Id] = i; return Task.CompletedTask; }
    public Task UpdateInvoiceAsync(SupplierInvoiceDto i, decimal o, CancellationToken ct) { _i[i.Id] = i with { Version = i.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<SupplierPrepaymentDto>> ListPrepaymentsAsync(Guid? p, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SupplierPrepaymentDto>>([]);
    public Task<SupplierPrepaymentDto?> GetPrepaymentAsync(Guid id, CancellationToken ct) => Task.FromResult<SupplierPrepaymentDto?>(null);
    public Task InsertPrepaymentAsync(SupplierPrepaymentDto p, decimal a, CancellationToken ct) => Task.CompletedTask;
    public Task UpdatePrepaymentAsync(SupplierPrepaymentDto p, decimal r, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<SupplierNoteDto>> ListNotesAsync(Guid? i, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SupplierNoteDto>>([]);
    public Task<SupplierNoteDto?> GetNoteAsync(Guid id, CancellationToken ct) => Task.FromResult<SupplierNoteDto?>(null);
    public Task InsertNoteAsync(SupplierNoteDto n, decimal a, decimal t, CancellationToken ct) => Task.CompletedTask;
    public Task UpdateNoteAsync(SupplierNoteDto n, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<EmployeeAdvanceDto>> ListAdvancesAsync(Guid? e, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<EmployeeAdvanceDto>>(_a.Values.ToList());
    public Task<EmployeeAdvanceDto?> GetAdvanceAsync(Guid id, CancellationToken ct) => Task.FromResult(_a.GetValueOrDefault(id));
    public Task<bool> HasOverdueUnsettledAdvanceAsync(Guid e, DateOnly d, CancellationToken ct) => Task.FromResult(HasOverdue);
    public Task InsertAdvanceAsync(EmployeeAdvanceDto a, decimal amt, CancellationToken ct) { _a[a.Id] = a; return Task.CompletedTask; }
    public Task UpdateAdvanceAsync(EmployeeAdvanceDto a, decimal s, CancellationToken ct) { _a[a.Id] = a with { Version = a.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<ExpenseClaimDto>> ListExpenseClaimsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ExpenseClaimDto>>([]);
    public Task InsertExpenseClaimAsync(ExpenseClaimDto c, decimal a, decimal t, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<InboundInvoiceDto>> ListInboundInvoicesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<InboundInvoiceDto>>([]);
    public Task<InboundInvoiceDto?> GetInboundInvoiceAsync(Guid id, CancellationToken ct) => Task.FromResult<InboundInvoiceDto?>(null);
    public Task<decimal> SumSameSellerSameDayCashGrossAsync(string m, DateOnly d, CancellationToken ct) => Task.FromResult(0m);
    public Task InsertInboundInvoiceAsync(InboundInvoiceDto i, decimal g, decimal v, CancellationToken ct) => Task.CompletedTask;
    public Task UpdateInboundInvoiceAsync(InboundInvoiceDto i, CancellationToken ct) => Task.CompletedTask;
}
