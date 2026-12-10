using System.Globalization;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Numbering;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Numbering;

/// <summary>
/// Counter liên tục không SEQUENCE (BLUEPRINT §3): tạo dòng nếu chưa có, <c>SELECT … FOR UPDATE</c>, tăng trong cùng transaction.
/// Rollback trả lại số (không gap); retry idempotent nhận lại số đã lưu trên chứng từ, không gọi lại service này.
/// </summary>
public sealed class NumberingService(ErpDbContext db, IExecutionScopeAccessor scopeAccessor) : INumberingService
{
    public async Task<DocumentNumber> NextAsync(NumberingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.DocType) || string.IsNullOrWhiteSpace(request.Series) || string.IsNullOrWhiteSpace(request.PeriodKey))
        {
            throw new ErpException(PlatformErrors.InvalidField("numbering", "platform.numbering.invalid_key", "Thiếu doc_type/series/period."));
        }

        var scope = scopeAccessor.Current;
        SqlParam[] key =
        [
            new("tenant", scope.RequiredTenant.Value),
            new("company", scope.RequiredCompany.Value),
            new("docType", request.DocType),
            new("series", request.Series),
            new("period", request.PeriodKey),
        ];

        await db.ExecuteAsync(
            "INSERT INTO platform.numbering_counter (tenant_id, company_id, doc_type, series, period_key) "
            + "VALUES (@tenant, @company, @docType, @series, @period) ON CONFLICT DO NOTHING",
            cancellationToken,
            key).ConfigureAwait(false);

        var next = await db.QuerySingleOrDefaultAsync(
            "SELECT next_number FROM platform.numbering_counter "
            + "WHERE tenant_id = @tenant AND company_id = @company AND doc_type = @docType AND series = @series AND period_key = @period FOR UPDATE",
            r => r.GetInt64(0),
            cancellationToken,
            key).ConfigureAwait(false);

        await db.ExecuteAsync(
            "UPDATE platform.numbering_counter SET next_number = next_number + 1, row_version = row_version + 1, updated_at = now() "
            + "WHERE tenant_id = @tenant AND company_id = @company AND doc_type = @docType AND series = @series AND period_key = @period",
            cancellationToken,
            key).ConfigureAwait(false);

        var formatted = string.Create(CultureInfo.InvariantCulture, $"{request.Series}-{request.PeriodKey}-{next:D6}");
        return new DocumentNumber(request.DocType, request.Series, request.PeriodKey, next, formatted);
    }
}
