namespace Erp.Core.Modules.Finance.Contracts;

/// <summary>PM-021: resolved company policy and immutable currency/rate snapshot, inside the caller transaction.</summary>
public sealed record ReceiptAccountingPlan(
    Guid LedgerId, string FunctionalCurrency, int FunctionalScale,
    decimal TransactionAmount, decimal FunctionalAmount, decimal FunctionalUnitCost,
    string TransactionCurrency, decimal ExchangeRate, string QuoteBasis, string? RateType, DateOnly? RateDate,
    Guid InventoryAccountId, Guid GrniAccountId, string PolicyVersion);

public interface IReceiptAccounting
{
    /// <summary>Resolve approved PM-021 mapping and lock GL/AP/INV periods before the caller locks its PO.</summary>
    Task<ReceiptAccountingPlan> PrepareAsync(Guid itemId, DateOnly date, string currency,
        decimal quantity, decimal unitPrice, CancellationToken ct);
    Task<IReadOnlyList<ReceiptAccountingPlan>> PrepareBatchAsync(IReadOnlyList<ReceiptAccountingInput> lines,
        DateOnly date, string currency, CancellationToken ct);
}

public sealed record ReceiptAccountingInput(Guid ItemId, decimal Quantity, decimal UnitPrice);
