using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Finance.Domain;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application.GetTrialBalance;

/// <summary>FIN-07 trial balance: projection từ ledger_balance_delta theo ledger/khoảng ngày; tổng tie-out tính trên toàn bộ tập.</summary>
[Capability("FIN-07")]
public sealed class GetTrialBalanceHandler(ITransactionRunner transactions, IPermissionService permissions, IFinanceQueries queries)
{
    public const int MaxPageSize = 1000;

    /// <summary>Khoảng tối đa một năm để bound IO; báo cáo dài hơn đi job/export (OPS-04).</summary>
    public const int MaxRangeDays = 366;

    public Task<TrialBalanceView> HandleAsync(TrialBalanceQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new List<FieldError>();
        if (query.LedgerId == Guid.Empty)
        {
            errors.Add(new FieldError("ledgerId", "platform.validation.required", "Bắt buộc ledger."));
        }

        if (query.ToDate < query.FromDate || query.ToDate.DayNumber - query.FromDate.DayNumber >= MaxRangeDays)
        {
            errors.Add(new FieldError("toDate", "finance.report.invalid_range", $"Khoảng ngày hợp lệ tối đa {MaxRangeDays} ngày."));
        }

        if (query.Limit is < 1 or > MaxPageSize)
        {
            errors.Add(new FieldError("limit", "platform.paging.limit", $"limit trong 1..{MaxPageSize}."));
        }

        JournalCommandSupport.ThrowIfAny(errors);
        return transactions.ReadAsync(
            async ct =>
            {
                await permissions.RequireAsync(FinancePermissions.ReportView, ct).ConfigureAwait(false);
                return await queries.GetTrialBalanceAsync(query, ct).ConfigureAwait(false)
                    ?? throw new ErpException(FinanceErrors.LedgerNotFound());
            },
            cancellationToken);
    }
}
