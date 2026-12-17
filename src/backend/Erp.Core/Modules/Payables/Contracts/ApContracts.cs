using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.Payables.Contracts;

public sealed record SupplierInvoiceDto(Guid Id, Guid LedgerId, Guid PartyId, string SupplierInvoiceNo, DateOnly InvoiceDate,
    DateOnly DueDate, string CurrencyCode, string ExchangeRate, string SubtotalAmount, string TaxAmount, string TotalAmount,
    string OpenAmount, string MatchStatus, bool IsHeld, string? HoldReason, string State, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, long Version)
{
    public IReadOnlyList<SupplierInvoiceLineDto> Lines { get; init; } = [];
    public bool MatchReady { get; init; }
}

public sealed record SupplierInvoiceLineInput(string Description, string Quantity, string NetAmount, string TaxAmount,
    Guid? PoId = null, Guid? PoLineId = null, Guid? ReceiptId = null);
public sealed record SupplierInvoiceLineDto(Guid Id, int LineNo, string Description, string Quantity, string NetAmount,
    string TaxAmount, Guid? PoId, Guid? PoLineId, Guid? ReceiptId);

public sealed record SupplierPrepaymentDto(Guid Id, Guid LedgerId, Guid PartyId, DateOnly PrepaymentDate, string CurrencyCode,
    string Amount, string RemainingAmount, string State, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record SupplierNoteDto(Guid Id, Guid LedgerId, Guid OriginalInvoiceId, string NoteKind, DateOnly NoteDate,
    string Amount, string TaxAmount, string Reason, string State, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record EmployeeAdvanceDto(Guid Id, Guid LedgerId, Guid EmployeeUserId, DateOnly AdvanceDate, DateOnly DueDate,
    string CurrencyCode, string Amount, string SettledAmount, string Purpose, string State, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record ExpenseClaimDto(Guid Id, Guid? AdvanceId, Guid EmployeeUserId, string ClaimRef, DateOnly ClaimDate,
    string Amount, string TaxAmount, string CurrencyCode, string State, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record InboundInvoiceDto(Guid Id, string SellerTaxId, string InvoiceSeries, string InvoiceNumber, DateOnly InvoiceDate,
    string TotalGross, string VatAmount, string PaymentMethod, string SellerMstStatus, string DeductibleStatus,
    string RuleVersion, string SourcePortal, string? EvidenceNote, long Version);

public static class ApComplianceRules
{
    public const decimal DefaultVnNonCashThresholdVnd = 5_000_000m;

    /// <summary>AP-10 (NĐ181/2025): kiểm điều kiện khấu trừ GTGT theo trạng thái MST người bán và ngưỡng thanh toán không dùng tiền mặt cộng dồn trong ngày.</summary>
    public static string EvaluateInboundDeductibility(string sellerMstStatus, string paymentMethod, decimal sameSellerSameDayGrossVnd, decimal thresholdVnd = DefaultVnNonCashThresholdVnd)
    {
        if (!string.Equals(sellerMstStatus, "active", StringComparison.OrdinalIgnoreCase))
            return "non_deductible_seller_invalid";
        if (string.Equals(paymentMethod, "cash", StringComparison.OrdinalIgnoreCase) && sameSellerSameDayGrossVnd >= thresholdVnd)
            return "non_deductible_cash_threshold";
        return "deductible";
    }
}
