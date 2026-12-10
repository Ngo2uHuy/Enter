using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Finance.Domain;
using Erp.Core.Platform.Reference;

namespace Erp.Core.Modules.Finance.Application.Posting;

/// <summary>
/// Chuẩn hóa input dòng thành <see cref="JournalLineData"/>: dòng ngoại tệ quy đổi functional = round(nguyên tệ × tỷ giá)
/// theo RoundingPolicy mặc định (AwayFromZero) và minor unit ledger currency; không tự chia chênh lệch vào dòng khác (ARCH §4.1).
/// </summary>
public sealed class JournalLineFactory(ILedgerStore ledgers, ICurrencyCatalog currencies)
{
    public const string QuotePerUnitOfFrom = "per_unit_of_from";
    public const string QuotePerUnitOfTo = "per_unit_of_to";

    public async Task<IReadOnlyList<JournalLineData>> BuildAsync(LedgerInfo ledger, IReadOnlyList<PostingLine> lines, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(lines);
        var functional = new Currency(ledger.FunctionalCurrency, ledger.FunctionalScale);
        var policy = RoundingPolicy.Default;
        var result = new List<JournalLineData>(lines.Count);

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var lineNo = i + 1L;
            var dimensionSetId = await ledgers.ResolveDimensionSetAsync(line.DimensionValueIds, cancellationToken).ConfigureAwait(false);
            var txnCode = string.IsNullOrEmpty(line.TransactionCurrency) ? functional.Code : line.TransactionCurrency;

            if (string.Equals(txnCode, functional.Code, StringComparison.Ordinal))
            {
                result.Add(new JournalLineData(line.AccountId, dimensionSetId, line.Description, line.Debit, line.Credit,
                    functional.Code, line.Debit, line.Credit, functional.MinorUnit, 1m, QuotePerUnitOfFrom, null, null));
                continue;
            }

            var txnCurrency = await currencies.FindAsync(txnCode, cancellationToken).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.InvalidField($"lines[{i}].currency", "platform.currency.unknown", "Loại tiền không tồn tại."));
            if (line.ExchangeRate is not { } rateValue || line.RateType is null || line.RateDate is not { } rateDate)
            {
                throw new ErpException(FinanceErrors.CurrencyRateRequired(lineNo));
            }

            var basis = line.RateQuoteBasis == QuotePerUnitOfTo ? RateQuoteBasis.PerUnitOfTo : RateQuoteBasis.PerUnitOfFrom;
            var rate = new ExchangeRate(txnCurrency, functional, rateValue, basis, line.RateType, rateDate, "manual");
            var txnDebit = line.TransactionDebit ?? 0m;
            var txnCredit = line.TransactionCredit ?? 0m;
            var debit = policy.RoundToMinorUnit(rate.ConvertUnrounded(txnDebit), functional);
            var credit = policy.RoundToMinorUnit(rate.ConvertUnrounded(txnCredit), functional);

            if ((line.Debit != 0m && line.Debit != debit) || (line.Credit != 0m && line.Credit != credit))
            {
                throw new ErpException(PlatformErrors.InvalidField($"lines[{i}]", "finance.journal.functional_mismatch", "Số tiền quy đổi không khớp nguyên tệ × tỷ giá."));
            }

            result.Add(new JournalLineData(line.AccountId, dimensionSetId, line.Description, debit, credit, txnCurrency.Code, txnDebit, txnCredit,
                txnCurrency.MinorUnit, rateValue, basis == RateQuoteBasis.PerUnitOfTo ? QuotePerUnitOfTo : QuotePerUnitOfFrom, line.RateType, rateDate));
        }

        return result;
    }
}
