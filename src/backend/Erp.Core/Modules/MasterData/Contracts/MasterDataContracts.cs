using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.MasterData.Contracts;

public sealed record PartyDto(Guid Id, string Code, string LegalName, string PartyKind, bool IsCustomer, bool IsSupplier,
    string? TaxId, string? NationalId, string? AddressLine, string? AdminUnitCode, string Status, Guid? MergedIntoPartyId, long Version);

public sealed record PartyBankAccountDto(Guid Id, Guid PartyId, string BankName, string? BankCode, string AccountNumber,
    string AccountHolder, string CurrencyCode, string Status, Guid ProposedBy, Guid? ApprovedBy, long Version);

public sealed record PartyMergeDto(Guid Id, Guid SourcePartyId, Guid TargetPartyId, Guid MergedBy, string Reason, DateTimeOffset MergedAt);

public sealed record UomDto(Guid Id, string Code, string Name, string Category, int DecimalPrecision, string Status, long Version);

public sealed record ItemDto(Guid Id, string Sku, string Name, string ItemType, string? CategoryCode, Guid BaseUomId,
    string BaseUomCode, string ValuationMethod, string? DefaultInventoryRole, string? DefaultRevenueRole,
    string? DefaultCogsRole, string Status, long Version);

public sealed record ItemUomConversionDto(Guid Id, Guid ItemId, Guid FromUomId, string FromUomCode, Guid ToUomId,
    string ToUomCode, string Factor, int RoundingScale, string Status, long Version);

public sealed record ExchangeRateDto(Guid Id, string RateType, string FromCurrency, string ToCurrency, string QuoteBasis,
    string Rate, DateOnly EffectiveDate, string SourceName, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record PaymentTermDto(Guid Id, string Code, string Name, int NetDays, int? CutoffDay, string HolidayPolicy, string Status, long Version);

public sealed record CoaAccountDto(Guid Id, string Code, string Name, string AccountType, string NormalSide,
    bool Postable, string Status, DateOnly EffectiveFrom, DateOnly? EffectiveTo, Guid? ParentId, bool UsedInJournals, long Version);

public sealed record AccountRoleBindingDto(Guid Id, string RegimeId, int FiscalYear, string AccountRole,
    Guid AccountId, string AccountCode, IReadOnlyList<string> RequiredDimensions, string BindingStatus, long Version);

public sealed record DimensionTypeDto(Guid Id, string Code, string Name, string Status);
public sealed record DimensionValueDto(Guid Id, Guid DimensionTypeId, string Code, string Name, string Status);

public static class MasterDataMath
{
    /// <summary>Chuyển đổi số lượng theo hệ số decimal và làm tròn MidpointRounding.AwayFromZero (MDM-03).</summary>
    public static decimal ConvertQuantity(decimal quantity, decimal factor, int targetScale)
    {
        if (quantity < 0m) throw new ArgumentOutOfRangeException(nameof(quantity), "Số lượng không âm.");
        if (factor <= 0m) throw new ArgumentOutOfRangeException(nameof(factor), "Hệ số quy đổi phải dương.");
        if (targetScale is < 0 or > 8) throw new ArgumentOutOfRangeException(nameof(targetScale), "Scale 0..8.");
        return RoundingPolicy.Default.Round(RoundingPolicy.Multiply(quantity, factor, "quantity"), targetScale);
    }

    /// <summary>Tính ngày đáo hạn theo netDays và holiday policy cuối tuần (MDM-05).</summary>
    public static DateOnly ComputeDueDate(DateOnly invoiceDate, int netDays, string holidayPolicy)
    {
        var due = invoiceDate.AddDays(netDays);
        if (holidayPolicy == "exact") return due;
        if (due.DayOfWeek == DayOfWeek.Saturday)
            return holidayPolicy == "previous_business_day" ? due.AddDays(-1) : due.AddDays(2);
        if (due.DayOfWeek == DayOfWeek.Sunday)
            return holidayPolicy == "previous_business_day" ? due.AddDays(-2) : due.AddDays(1);
        return due;
    }
}
