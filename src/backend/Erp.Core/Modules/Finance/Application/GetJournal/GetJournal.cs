using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application.GetJournal;

/// <summary>Query handler: projection, transaction READ ONLY, không mutate domain.</summary>
[Capability("FIN-03")]
public sealed class GetJournalHandler(ITransactionRunner transactions, IPermissionService permissions, IFinanceQueries queries)
{
    public const int MaxPageSize = 200;

    public Task<JournalView> GetAsync(Guid journalId, CancellationToken cancellationToken)
        => transactions.ReadAsync(
            async ct =>
            {
                await permissions.RequireAsync(FinancePermissions.JournalView, ct).ConfigureAwait(false);
                return await queries.GetJournalAsync(journalId, ct).ConfigureAwait(false)
                    ?? throw new ErpException(PlatformErrors.NotFound("journal"));
            },
            cancellationToken);

    public Task<Page<JournalSummary>> ListAsync(JournalListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Limit is < 1 or > MaxPageSize)
        {
            throw new ErpException(PlatformErrors.InvalidField("limit", "platform.paging.limit", $"limit trong 1..{MaxPageSize}."));
        }

        if (query.State is not null && query.State is not ("draft" or "submitted" or "approved" or "posted" or "rejected" or "cancelled"))
        {
            throw new ErpException(PlatformErrors.InvalidField("state", "platform.filter.not_allowed", "Giá trị state không hợp lệ."));
        }

        if (query.LedgerId == Guid.Empty || query.AccountId == Guid.Empty)
        {
            throw new ErpException(PlatformErrors.InvalidField("ledgerId", "platform.filter.not_allowed", "Ledger/account filter must be a non-empty identifier."));
        }
        if (query.FromDate is not null && query.ToDate is not null && query.ToDate < query.FromDate)
        {
            throw new ErpException(PlatformErrors.InvalidField("toDate", "finance.report.invalid_range", "toDate must not precede fromDate."));
        }

        return transactions.ReadAsync(
            async ct =>
            {
                await permissions.RequireAsync(FinancePermissions.JournalView, ct).ConfigureAwait(false);
                if (query.AccountId is not null)
                {
                    await permissions.RequireAsync(FinancePermissions.ReportDrilldown, ct).ConfigureAwait(false);
                }
                return await queries.ListJournalsAsync(query, ct).ConfigureAwait(false);
            },
            cancellationToken);
    }
}
