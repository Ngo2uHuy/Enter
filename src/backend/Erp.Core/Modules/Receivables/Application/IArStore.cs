using Erp.Core.Modules.Receivables.Contracts;

namespace Erp.Core.Modules.Receivables.Application;

public interface IArStore
{
    Task<IReadOnlyList<CustomerInvoiceDto>> ListInvoicesAsync(Guid? partyId, int limit, CancellationToken ct);
    Task<CustomerInvoiceDto?> GetInvoiceAsync(Guid id, CancellationToken ct);
    Task InsertInvoiceAsync(CustomerInvoiceDto inv, decimal sub, decimal tax, decimal tot, decimal rate, CancellationToken ct);
    Task UpdateInvoiceAsync(CustomerInvoiceDto inv, decimal openAmount, CancellationToken ct);
    Task<IReadOnlyList<CustomerReceiptDto>> ListReceiptsAsync(Guid? partyId, int limit, CancellationToken ct);
    Task<CustomerReceiptDto?> GetReceiptAsync(Guid id, CancellationToken ct);
    Task InsertReceiptAsync(CustomerReceiptDto rcpt, decimal amt, decimal rate, decimal disc, CancellationToken ct);
    Task UpdateReceiptAsync(CustomerReceiptDto rcpt, decimal unapplied, CancellationToken ct);
    Task InsertAllocationAsync(ReceiptAllocationDto alloc, decimal amt, decimal disc, CancellationToken ct);
    Task<IReadOnlyList<ReceiptAllocationDto>> ListAllocationsForPartyAsync(Guid partyId, CancellationToken ct);
    Task<IReadOnlyList<CustomerNoteDto>> ListNotesAsync(Guid? invoiceId, int limit, CancellationToken ct);
    Task<CustomerNoteDto?> GetNoteAsync(Guid id, CancellationToken ct);
    Task InsertNoteAsync(CustomerNoteDto note, decimal amt, decimal tax, CancellationToken ct);
    Task UpdateNoteAsync(CustomerNoteDto note, CancellationToken ct);
}
