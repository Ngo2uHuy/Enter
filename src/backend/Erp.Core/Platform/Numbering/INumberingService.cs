namespace Erp.Core.Platform.Numbering;

/// <summary>
/// Khóa counter <c>(tenant, company, doc_type, series, period_key)</c>. Không dùng SEQUENCE cho loại liên tục (BLUEPRINT §3).
/// </summary>
public sealed record NumberingRequest(string DocType, string Series, string PeriodKey);

public sealed record DocumentNumber(string DocType, string Series, string PeriodKey, long Sequence, string Formatted);

public interface INumberingService
{
    /// <summary>
    /// Cấp số trong transaction nghiệp vụ hiện hành bằng <c>SELECT … FOR UPDATE</c>. MUST là lock cuối cùng theo ARCH-TXN-05
    /// (sau period, source document, balance, open item, outbox stream) để giữ khóa counter ngắn nhất.
    /// </summary>
    Task<DocumentNumber> NextAsync(NumberingRequest request, CancellationToken cancellationToken);
}
