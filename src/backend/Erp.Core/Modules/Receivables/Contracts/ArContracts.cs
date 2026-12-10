namespace Erp.Core.Modules.Receivables.Contracts;

public sealed record CustomerInvoiceDto(Guid Id, Guid LedgerId, Guid PartyId, string? InvoiceNumber, DateOnly InvoiceDate,
    DateOnly DueDate, string CurrencyCode, string ExchangeRate, string SubtotalAmount, string TaxAmount,
    string TotalAmount, string OpenAmount, string State, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record CustomerReceiptDto(Guid Id, Guid LedgerId, Guid PartyId, string? ReceiptNumber, DateOnly ReceiptDate,
    string CurrencyCode, string ExchangeRate, string Amount, string UnappliedAmount, string PaymentDiscount,
    string State, Guid? JournalId, Guid CreatedBy, long Version);

public sealed record ReceiptAllocationDto(Guid Id, Guid ReceiptId, Guid InvoiceId, DateOnly AllocationDate,
    string AllocatedAmount, string DiscountAmount, string Status, long Version);

public sealed record CustomerNoteDto(Guid Id, Guid LedgerId, Guid OriginalInvoiceId, string NoteKind, DateOnly NoteDate,
    string Amount, string TaxAmount, string Reason, string State, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record AgingBucketDto(Guid PartyId, string Current, string Days1To30, string Days31To60, string Days61To90, string Over90, string TotalOpen);

public static class ArAgingMath
{
    /// <summary>ALG-14: tính tuổi nợ phải thu tại ngày as-of, bỏ qua mọi chứng từ và phân bổ phát sinh sau ngày cutoff.</summary>
    public static AgingBucketDto ComputeAsOf(Guid partyId, DateOnly asOf,
        IReadOnlyList<(Guid InvoiceId, DateOnly InvoiceDate, DateOnly DueDate, decimal TotalAmount)> invoices,
        IReadOnlyList<(Guid InvoiceId, DateOnly AllocDate, decimal Amount)> allocations)
    {
        decimal cur = 0m, b30 = 0m, b60 = 0m, b90 = 0m, over = 0m;
        var paidByInv = allocations.Where(a => a.AllocDate <= asOf)
            .GroupBy(a => a.InvoiceId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        foreach (var inv in invoices.Where(i => i.InvoiceDate <= asOf))
        {
            var open = inv.TotalAmount - paidByInv.GetValueOrDefault(inv.InvoiceId, 0m);
            if (open <= 0m) continue;
            var overdue = asOf.DayNumber - inv.DueDate.DayNumber;
            if (overdue <= 0) cur += open;
            else if (overdue <= 30) b30 += open;
            else if (overdue <= 60) b60 += open;
            else if (overdue <= 90) b90 += open;
            else over += open;
        }
        var tot = cur + b30 + b60 + b90 + over;
        return new(partyId, Erp.BuildingBlocks.Numerics.DecimalText.Format(cur), Erp.BuildingBlocks.Numerics.DecimalText.Format(b30),
            Erp.BuildingBlocks.Numerics.DecimalText.Format(b60), Erp.BuildingBlocks.Numerics.DecimalText.Format(b90),
            Erp.BuildingBlocks.Numerics.DecimalText.Format(over), Erp.BuildingBlocks.Numerics.DecimalText.Format(tot));
    }
}
