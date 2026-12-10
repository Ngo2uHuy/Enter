using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.Tax.Contracts;

public sealed record VatFactDto(Guid Id, string Direction, string SourceType, Guid SourceId, string TaxCode,
    DateOnly TaxDate, string TaxPeriodKey, string NetAmount, string TaxAmount, bool Recoverable, string CurrencyCode);

public sealed record EinvoiceSeriesDto(Guid Id, string ProviderCode, string FormCode, string SeriesCode,
    bool HasTaxAuthorityCode, bool IsPosCashRegister, string XmlSchemaVersion, string NumberingOwner,
    DateOnly EffectiveFrom, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record EinvoiceDocumentDto(Guid Id, Guid SeriesId, Guid SourceInvoiceId, string InternalRequestRef,
    string? ProviderInvoiceNo, string? TaxAuthorityCode, string PaymentMethod, bool IsPosCashRegister,
    bool IsRegisteredAsset, string XmlSchemaVersion, string TotalAmount, string VatAmount, string Status,
    string? LockedCorrectionMethod, Guid? SignedBy, Guid IssuedBy, long Version);

public sealed record EinvoiceCorrectionDto(Guid Id, Guid OriginalDocumentId, string CorrectionMethod, string Reason,
    string DeltaAmount, string? Notice04ssRef, string Status, Guid ProposedBy, Guid? ApprovedBy, long Version);

public sealed record TaxReturnDto(Guid Id, string ReturnKind, string TaxPeriodKey, string SchemaVersion,
    string PayableAmount, string PayloadJson, string Status, string? FilingConfirmationNo, DateTimeOffset? FiledAt,
    Guid PreparedBy, Guid? ApprovedBy, long Version);

public sealed record WithholdingFactDto(Guid Id, string Kind, string PartyRef, DateOnly TaxDate, string GrossAmount,
    string TaxRate, string WithheldAmount, string CurrencyCode, string RuleVersion, string Status, long Version);

public sealed record CitWorkingPaperDto(Guid Id, int FiscalYear, string PeriodKind, string AccountingProfit,
    string NondeductibleExpenses, string? NondeductibleReasonCode, string TaxableIncome, string CitRate,
    string CitExpense, string Status, Guid PreparedBy, Guid? ApprovedBy, long Version);

public sealed record FctRecordDto(Guid Id, string ContractorName, string ContractMode, string ContractAmount,
    string VatRate, string CitRate, string FctVatAmount, string FctCitAmount, string CurrencyCode,
    string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record PitCertificateDto(Guid Id, string CertificateNo, string RecipientName, string RecipientTaxId,
    string TaxPeriodKey, string TaxableIncome, string PitWithheld, string PolicyVersion, string Status, long Version);

public sealed record PitBracket(decimal UpperBound, decimal Rate);

public static class TaxExtendedMath
{
    /// <summary>TAX-04 (NĐ254/2026): cấm đổi phương thức sửa sau lần đầu; HĐ máy tính tiền hoặc tài sản đăng ký bắt buộc thay thế.</summary>
    public static void ValidateEinvoiceCorrectionMethod(EinvoiceDocumentDto original, string requestedMethod)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (requestedMethod is not ("adjust" or "replace" or "notice_04ss"))
            throw new ErpException(PlatformErrors.InvalidField("correctionMethod", "tax.einvoice.invalid_correction", "Use adjust, replace, or notice_04ss (no hard void/cancel)."));
        if (requestedMethod == "notice_04ss") return;
        if ((original.IsPosCashRegister || original.IsRegisteredAsset) && requestedMethod != "replace")
            throw new ErpException(new ErpError("tax.einvoice.replace_required", ErrorKind.Conflict, "POS cash-register and registered-asset invoices require replacement (NĐ254/2026)."));
        if (original.LockedCorrectionMethod is not null && !string.Equals(original.LockedCorrectionMethod, requestedMethod, StringComparison.Ordinal))
            throw new ErpException(new ErpError("tax.einvoice.method_locked", ErrorKind.Conflict, $"Correction method is locked to '{original.LockedCorrectionMethod}' (TAX-04)."));
    }

    /// <summary>TAX-10 (Q15, PM-094/095): tính thuế nhà thầu cho hợp đồng gross hoặc net (gross-up) bằng decimal.</summary>
    public static (decimal FctCit, decimal FctVat) ComputeFct(decimal contractAmount, decimal citRate, decimal vatRate, string mode, int scale)
    {
        if (contractAmount <= 0m || citRate is < 0m or >= 1m || vatRate is < 0m or >= 1m)
            throw new ErpException(PlatformErrors.InvalidField("contractAmount", "tax.fct.invalid", "Invalid FCT input."));
        var rp = RoundingPolicy.Default;
        if (mode == "net")
        {
            var citBase = RoundingPolicy.Divide(contractAmount, 1m - citRate, "citRate");
            var fctCit = rp.Round(RoundingPolicy.Multiply(citBase, citRate, "citBase"), scale);
            var vatBase = RoundingPolicy.Divide(citBase, 1m - vatRate, "vatRate");
            var fctVat = rp.Round(RoundingPolicy.Multiply(vatBase, vatRate, "vatBase"), scale);
            return (fctCit, fctVat);
        }
        var gCit = rp.Round(RoundingPolicy.Multiply(contractAmount, citRate, "contractAmount"), scale);
        var gVat = rp.Round(RoundingPolicy.Multiply(contractAmount, vatRate, "contractAmount"), scale);
        return (gCit, gVat);
    }

    /// <summary>ALG-31 / TAX-11: tính thuế TNCN biểu lũy tiến từng phần theo bảng bậc hiệu lực (không hardcode bậc cố định).</summary>
    public static decimal ComputeProgressivePit(decimal taxableIncome, IReadOnlyList<PitBracket> brackets, int scale = 0)
    {
        ArgumentNullException.ThrowIfNull(brackets);
        if (taxableIncome <= 0m) return 0m;
        decimal prev = 0m, total = 0m;
        foreach (var b in brackets)
        {
            if (taxableIncome <= prev) break;
            var slice = Math.Min(taxableIncome, b.UpperBound) - prev;
            if (slice > 0m) total += RoundingPolicy.Multiply(slice, b.Rate, "taxableIncome");
            prev = b.UpperBound;
        }
        return RoundingPolicy.Default.Round(total, scale);
    }
}
