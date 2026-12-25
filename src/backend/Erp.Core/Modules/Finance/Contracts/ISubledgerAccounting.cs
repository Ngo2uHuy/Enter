namespace Erp.Core.Modules.Finance.Contracts;

/// <summary>Input line basis for PM-022 supplier invoice accounting (AP-01 / PUR-05).</summary>
public sealed record ApInvoiceLineBasis(Guid Id, decimal Quantity, decimal NetAmount, decimal TaxAmount, Guid? ReceiptId);

/// <summary>Server-resolved, balanced subledger posting plan ready for IPostingService.</summary>
public sealed record SubledgerPostingPlan(string PolicyVersion, string PostingPurpose, IReadOnlyList<PostingLine> Lines);

/// <summary>Authoritative PM-022 accounting resolver for AP supplier invoices (clears GRNI, allocates variance, VAT &amp; AP control).</summary>
public interface IApInvoiceAccounting
{
    Task<SubledgerPostingPlan> PrepareApInvoiceAsync(Guid ledgerId, DateOnly invoiceDate, string currency, decimal exchangeRate,
        decimal subtotal, decimal tax, IReadOnlyList<ApInvoiceLineBasis> lines, CancellationToken ct);
}

/// <summary>Authoritative PM-030 / PM-050 accounting resolver for CAS-02 cash/bank payment release.</summary>
public interface ITreasuryAccounting
{
    Task<SubledgerPostingPlan> PrepareCashPaymentAsync(Guid ledgerId, Guid cashAccountId, string direction, DateOnly paymentDate,
        string currency, decimal amount, Guid? apInvoiceId, CancellationToken ct);
}

/// <summary>Server-resolved PM-027 purchase return plan (clears GRNI/AP and credits inventory at receipt lineage).</summary>
public sealed record PurchaseReturnPostingPlan(Guid LedgerId, string FunctionalCurrency, int FunctionalScale,
    decimal FunctionalValue, decimal UnitCost, string PolicyVersion, IReadOnlyList<PostingLine> Lines);

public interface IPurchaseReturnAccounting
{
    Task<PurchaseReturnPostingPlan> PreparePurchaseReturnAsync(Guid receiptId, decimal returnQty, DateOnly postingDate, CancellationToken ct);
}

/// <summary>Authoritative PM-021 service acceptance accounting resolver (PUR-04 service items without stock movement).</summary>
public interface IServiceAcceptanceAccounting
{
    Task<ReceiptAccountingPlan> PrepareServiceAcceptanceAsync(Guid itemId, DateOnly date, string currency, decimal quantity, decimal unitPrice, CancellationToken ct);
}
