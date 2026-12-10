using System.Security.Cryptography;
using System.Text;
using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.Treasury.Contracts;

public sealed record CashAccountDto(Guid Id, string Code, string Name, string AccountKind, string? BankName, string? AccountNumber,
    string CurrencyCode, Guid GlAccountId, Guid? AuthorizedSignerId, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record CashPaymentDto(Guid Id, Guid LedgerId, Guid CashAccountId, string Direction, DateOnly PaymentDate,
    Guid? PartyId, Guid? ApInvoiceId, string CurrencyCode, string Amount, string BeneficiarySnapshot, string Purpose,
    string State, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, Guid? ReleasedBy, long Version);

public sealed record CashTransferDto(Guid Id, Guid LedgerId, Guid SourceAccountId, Guid TargetAccountId, DateOnly TransferDate,
    string Amount, string FeeAmount, string CurrencyCode, string State, Guid? JournalId, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record BankStatementLineDto(Guid Id, Guid CashAccountId, DateOnly StatementDate, string BankRef, string Description,
    string Amount, string CurrencyCode, string LineHash, Guid? MatchedPaymentId, bool Reconciled, long Version);

public sealed record PaymentBatchExportDto(Guid Id, Guid CashAccountId, string BankFormat, IReadOnlyList<Guid> PaymentIds,
    string TotalAmount, string CurrencyCode, string ManifestSha256, long ExportCount, string Status, Guid ExportedBy, long Version);

public sealed record BankLoanDto(Guid Id, Guid LedgerId, string ContractNo, string LenderName, string PrincipalAmount,
    string OutstandingPrincipal, string AnnualInterestRate, int DayCountBasis, string CurrencyCode,
    DateOnly StartDate, DateOnly MaturityDate, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public static class TreasuryMath
{
    /// <summary>CAS-11 (PM-059): dồn tích lãi vay = gốc × lãi suất năm × số ngày / cơ sở ngày (360/365), làm tròn decimal.</summary>
    public static decimal ComputeInterestAccrual(decimal outstandingPrincipal, decimal annualRate, int days, int dayCountBasis, int minorUnit)
    {
        if (outstandingPrincipal < 0m || annualRate < 0m || days <= 0 || dayCountBasis is not (360 or 365))
            throw new ArgumentOutOfRangeException(nameof(days), "Invalid interest accrual parameters.");
        var yearly = RoundingPolicy.Multiply(outstandingPrincipal, annualRate, "principal");
        var scaled = RoundingPolicy.Multiply(yearly, days, "days");
        return RoundingPolicy.Default.Round(RoundingPolicy.Divide(scaled, dayCountBasis, "dayCountBasis"), minorUnit);
    }

    /// <summary>CAS-06: tính SHA-256 bất biến của manifest xuất file thanh toán ngân hàng.</summary>
    public static string ComputeBatchManifestHash(Guid cashAccountId, string format, IReadOnlyList<Guid> paymentIds, decimal totalAmount, string currency)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{cashAccountId:D}|{format}|{string.Join(',', paymentIds.OrderBy(x => x))}|{DecimalText.Format(totalAmount)}|{currency}")));

    public static string ComputeStatementLineHash(Guid cashAccountId, DateOnly date, string bankRef, decimal amount, string currency)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{cashAccountId:D}|{date:O}|{bankRef.Trim()}|{DecimalText.Format(amount)}|{currency}")));
}
