using Erp.Core.Modules.Payables.Contracts;

namespace Erp.Core.Modules.Payables.Application;

public interface IApStore
{
    Task<IReadOnlyList<SupplierInvoiceDto>> ListInvoicesAsync(Guid? partyId, int limit, CancellationToken ct);
    Task<SupplierInvoiceDto?> GetInvoiceAsync(Guid id, CancellationToken ct);
    Task LockInvoiceSourcesAsync(Guid id, CancellationToken ct);
    Task<SupplierInvoiceDto?> LockInvoiceAsync(Guid id, CancellationToken ct);
    Task InsertInvoiceLinesAsync(Guid invoiceId, IReadOnlyList<SupplierInvoiceLineDto> lines, CancellationToken ct);
    Task<bool> IsInvoiceMatchReadyAsync(Guid id, CancellationToken ct);
    Task ClearInvoiceMatchesAsync(Guid id, CancellationToken ct);
    Task InsertInvoiceAsync(SupplierInvoiceDto inv, decimal sub, decimal tax, decimal tot, decimal rate, CancellationToken ct);
    Task UpdateInvoiceAsync(SupplierInvoiceDto inv, decimal openAmount, CancellationToken ct);
    Task<IReadOnlyList<SupplierPrepaymentDto>> ListPrepaymentsAsync(Guid? partyId, int limit, CancellationToken ct);
    Task<SupplierPrepaymentDto?> GetPrepaymentAsync(Guid id, CancellationToken ct);
    Task InsertPrepaymentAsync(SupplierPrepaymentDto p, decimal amt, CancellationToken ct);
    Task UpdatePrepaymentAsync(SupplierPrepaymentDto p, decimal rem, CancellationToken ct);
    Task<IReadOnlyList<SupplierNoteDto>> ListNotesAsync(Guid? invoiceId, int limit, CancellationToken ct);
    Task<SupplierNoteDto?> GetNoteAsync(Guid id, CancellationToken ct);
    Task InsertNoteAsync(SupplierNoteDto n, decimal amt, decimal tax, CancellationToken ct);
    Task UpdateNoteAsync(SupplierNoteDto n, CancellationToken ct);
    Task<IReadOnlyList<EmployeeAdvanceDto>> ListAdvancesAsync(Guid? employeeUserId, int limit, CancellationToken ct);
    Task<EmployeeAdvanceDto?> GetAdvanceAsync(Guid id, CancellationToken ct);
    Task<bool> HasOverdueUnsettledAdvanceAsync(Guid employeeUserId, DateOnly asOf, CancellationToken ct);
    Task InsertAdvanceAsync(EmployeeAdvanceDto a, decimal amt, CancellationToken ct);
    Task UpdateAdvanceAsync(EmployeeAdvanceDto a, decimal settled, CancellationToken ct);
    Task<IReadOnlyList<ExpenseClaimDto>> ListExpenseClaimsAsync(int limit, CancellationToken ct);
    Task InsertExpenseClaimAsync(ExpenseClaimDto c, decimal amt, decimal tax, CancellationToken ct);
    Task<IReadOnlyList<InboundInvoiceDto>> ListInboundInvoicesAsync(int limit, CancellationToken ct);
    Task<InboundInvoiceDto?> GetInboundInvoiceAsync(Guid id, CancellationToken ct);
    Task<decimal> SumSameSellerSameDayCashGrossAsync(string sellerTaxId, DateOnly date, CancellationToken ct);
    Task InsertInboundInvoiceAsync(InboundInvoiceDto i, decimal gross, decimal vat, CancellationToken ct);
    Task UpdateInboundInvoiceAsync(InboundInvoiceDto i, CancellationToken ct);
}
