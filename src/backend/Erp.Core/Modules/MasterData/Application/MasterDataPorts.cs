using Erp.Core.Modules.MasterData.Contracts;

namespace Erp.Core.Modules.MasterData.Application;

public sealed record SavePartyCommand(Guid? Id, long? Version, string Code, string LegalName, string PartyKind,
    bool IsCustomer, bool IsSupplier, string? TaxId, string? NationalId, string? AddressLine, string? AdminUnitCode, string Status);

public sealed record ProposePartyBankCommand(Guid PartyId, string BankName, string? BankCode, string AccountNumber, string AccountHolder, string CurrencyCode);
public sealed record MergePartyCommand(Guid SourcePartyId, long SourceVersion, Guid TargetPartyId, string Reason);
public sealed record CreateUomCommand(string Code, string Name, string Category, int DecimalPrecision);
public sealed record SaveItemCommand(Guid? Id, long? Version, string Sku, string Name, string ItemType, string? CategoryCode,
    Guid BaseUomId, string ValuationMethod, string? DefaultInventoryRole, string? DefaultRevenueRole, string? DefaultCogsRole, string Status);
public sealed record CreateItemConversionCommand(Guid ItemId, Guid FromUomId, Guid ToUomId, string Factor, int RoundingScale);
public sealed record CreateExchangeRateCommand(string RateType, string FromCurrency, string ToCurrency, string QuoteBasis, string Rate, DateOnly EffectiveDate, string SourceName);
public sealed record CreatePaymentTermCommand(string Code, string Name, int NetDays, int? CutoffDay, string HolidayPolicy);
public sealed record SaveCoaAccountCommand(Guid? Id, long? Version, string Code, string Name, string AccountType, string NormalSide,
    bool Postable, string Status, DateOnly EffectiveFrom, DateOnly? EffectiveTo, Guid? ParentId);
public sealed record SaveAccountRoleBindingCommand(string RegimeId, int FiscalYear, string AccountRole, Guid AccountId, IReadOnlyList<string> RequiredDimensions, string BindingStatus);

public interface IPartyStore
{
    Task<IReadOnlyList<PartyDto>> ListPartiesAsync(string? afterCode, int limit, CancellationToken ct);
    Task<PartyDto?> GetPartyAsync(Guid id, CancellationToken ct);
    Task InsertPartyAsync(PartyDto party, CancellationToken ct);
    Task UpdatePartyAsync(PartyDto party, CancellationToken ct);
    Task<IReadOnlyList<PartyBankAccountDto>> ListBankAccountsAsync(Guid partyId, CancellationToken ct);
    Task<PartyBankAccountDto?> GetBankAccountAsync(Guid id, CancellationToken ct);
    Task InsertBankAccountAsync(PartyBankAccountDto bank, CancellationToken ct);
    Task ApproveBankAccountAsync(PartyBankAccountDto bank, Guid approvedBy, CancellationToken ct);
    Task MergePartyAsync(PartyDto source, PartyDto target, PartyMergeDto log, CancellationToken ct);
}

public interface IItemUomStore
{
    Task<IReadOnlyList<UomDto>> ListUomsAsync(string? afterCode, int limit, CancellationToken ct);
    Task<UomDto?> GetUomAsync(Guid id, CancellationToken ct);
    Task InsertUomAsync(UomDto uom, CancellationToken ct);
    Task<IReadOnlyList<ItemDto>> ListItemsAsync(string? afterSku, int limit, CancellationToken ct);
    Task<ItemDto?> GetItemAsync(Guid id, CancellationToken ct);
    Task InsertItemAsync(ItemDto item, CancellationToken ct);
    Task UpdateItemAsync(ItemDto item, CancellationToken ct);
    Task<IReadOnlyList<ItemUomConversionDto>> ListConversionsAsync(Guid itemId, CancellationToken ct);
    Task InsertConversionAsync(ItemUomConversionDto conversion, CancellationToken ct);
}

public interface IRatesTermsCoaStore
{
    Task<IReadOnlyList<ExchangeRateDto>> ListRatesAsync(string? rateType, DateOnly? asOf, int limit, CancellationToken ct);
    Task<ExchangeRateDto?> GetRateAsync(Guid id, CancellationToken ct);
    Task InsertRateAsync(ExchangeRateDto rate, decimal numericRate, CancellationToken ct);
    Task ApproveRateAsync(ExchangeRateDto rate, Guid approvedBy, CancellationToken ct);
    Task<IReadOnlyList<PaymentTermDto>> ListPaymentTermsAsync(string? afterCode, int limit, CancellationToken ct);
    Task InsertPaymentTermAsync(PaymentTermDto term, CancellationToken ct);
    Task<IReadOnlyList<CoaAccountDto>> ListAccountsAsync(string? afterCode, int limit, CancellationToken ct);
    Task<CoaAccountDto?> GetAccountAsync(Guid id, CancellationToken ct);
    Task InsertAccountAsync(CoaAccountDto account, CancellationToken ct);
    Task UpdateAccountAsync(CoaAccountDto account, CancellationToken ct);
    Task<IReadOnlyList<AccountRoleBindingDto>> ListRoleBindingsAsync(string? regimeId, int? fiscalYear, CancellationToken ct);
    Task UpsertRoleBindingAsync(AccountRoleBindingDto binding, CancellationToken ct);
}
