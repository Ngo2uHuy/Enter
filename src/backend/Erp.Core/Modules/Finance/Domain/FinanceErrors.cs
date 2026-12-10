using Erp.BuildingBlocks.Errors;

namespace Erp.Core.Modules.Finance.Domain;

/// <summary>Code lỗi Finance ổn định (hợp đồng client). SQL guard dùng cùng code qua SQLSTATE lớp ER.</summary>
public static class FinanceErrors
{
    public static ErpError InvalidState(string current, string action)
        => new("finance.journal.invalid_state", ErrorKind.Conflict, $"Không thể {action} journal ở trạng thái {current}.");

    public static ErpError LinesRequired()
        => new("finance.journal.lines_required", ErrorKind.Validation, "Journal cần ít nhất hai dòng.");

    public static ErpError LineOneSided(long lineNo)
        => PlatformErrors.InvalidField($"lines[{lineNo - 1}]", "finance.journal.line_one_sided", "Mỗi dòng chỉ có Nợ hoặc Có, giá trị dương.");

    public static ErpError AmountScale(long lineNo, int scale)
        => PlatformErrors.InvalidField($"lines[{lineNo - 1}]", "finance.journal.amount_scale", $"Số tiền phải làm tròn tới {scale} chữ số thập phân của loại tiền.");

    public static ErpError Unbalanced(decimal debit, decimal credit)
        => new("finance.journal.unbalanced", ErrorKind.BusinessRule, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Tổng Nợ {debit} khác tổng Có {credit}."));

    public static ErpError UnbalancedTransactionCurrency()
        => new("finance.journal.unbalanced_transaction_currency", ErrorKind.BusinessRule, "Journal đơn tiền tệ phải cân cả theo nguyên tệ.");

    public static ErpError LedgerNotFound()
        => new("finance.ledger.not_found", ErrorKind.Validation, "Ledger không tồn tại hoặc không active trong company.");

    public static ErpError PeriodNotFound()
        => new("finance.period.not_found", ErrorKind.BusinessRule, "Không có kỳ kế toán cho ngày hạch toán.");

    public static ErpError PeriodClosed()
        => new("finance.period.closed", ErrorKind.BusinessRule, "Kỳ kế toán đã khóa cho ngày hạch toán.");

    public static ErpError AccountNotPostable(long lineNo)
        => PlatformErrors.InvalidField($"lines[{lineNo - 1}].accountId", "finance.account.not_postable", "Tài khoản không tồn tại, không active, hết hiệu lực hoặc không cho hạch toán.");

    public static ErpError DimensionRequired(long lineNo)
        => PlatformErrors.InvalidField($"lines[{lineNo - 1}].dimensions", "finance.dimension.required_missing", "Thiếu dimension bắt buộc theo tài khoản.");

    public static ErpError DimensionInvalid()
        => PlatformErrors.InvalidField("dimensions", "finance.dimension.invalid", "Dimension không tồn tại/không active hoặc trùng loại.");

    public static ErpError AlreadyReversed()
        => new("finance.journal.already_reversed", ErrorKind.Conflict, "Journal đã có bút toán đảo.");

    public static ErpError ReasonRequired()
        => PlatformErrors.InvalidField("reason", "finance.journal.reason_required", "Bắt buộc lý do.");

    public static ErpError DuplicateSource()
        => new("finance.posting.duplicate_source", ErrorKind.Conflict, "Nguồn chứng từ này đã được ghi sổ.");

    public static ErpError PeriodNotLocked()
        => new("finance.posting.period_not_locked", ErrorKind.BusinessRule, "Kỳ chưa được khóa trước khi post (lock order).");

    public static ErpError CurrencyRateRequired(long lineNo)
        => PlatformErrors.InvalidField($"lines[{lineNo - 1}].exchangeRate", "finance.journal.rate_required", "Dòng ngoại tệ cần tỷ giá, loại tỷ giá và ngày tỷ giá.");
}
