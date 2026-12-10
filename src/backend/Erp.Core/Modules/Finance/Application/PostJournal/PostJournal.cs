using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Application.Posting;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application.PostJournal;

public sealed record PostJournalCommand(Guid JournalId, long ExpectedVersion);

/// <summary>
/// TEMPLATE posting slice (FIN-03/06). Lock order ARCH-TXN-05 trong một transaction:
/// idempotency row (runner) → fiscal_period FOR SHARE → journal header FOR UPDATE → source registry/balance delta →
/// outbox stream → numbering_counter FOR UPDATE (cuối) → seal; completed + số chứng từ cùng transaction.
/// </summary>
[Capability("FIN-03")]
[Capability("FIN-06")]
public sealed class PostJournalHandler(
    ITransactionRunner transactions,
    IPermissionService permissions,
    IdempotencyCompletion idempotency,
    IJournalStore journals,
    PostingService posting,
    IExecutionScopeAccessor scope)
{
    public Task<JournalCommandResult> HandleAsync(PostJournalCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return transactions.ExecuteAsync(
            async ct =>
            {
                await permissions.RequireAsync(FinancePermissions.JournalPost, ct).ConfigureAwait(false);
                if (idempotency.Replay is { } replay)
                {
                    return await JournalCommandSupport.ReplayAsync(journals, replay, ct).ConfigureAwait(false);
                }

                // Đọc không khóa để biết ledger/ngày → khóa kỳ trước, rồi mới khóa header (không đảo thứ tự lock).
                var header = await journals.GetHeaderAsync(command.JournalId, ct).ConfigureAwait(false)
                    ?? throw new ErpException(PlatformErrors.NotFound("journal"));
                await posting.LockPeriodAsync(header.LedgerId, header.PostingDate, ct).ConfigureAwait(false);

                var journal = await journals.LoadForUpdateAsync(command.JournalId, ct).ConfigureAwait(false)
                    ?? throw new ErpException(PlatformErrors.NotFound("journal"));
                journal.EnsureCanPost(scope.Current.RequiredUser, command.ExpectedVersion);

                var posted = await posting.PostApprovedAsync(journal, ct).ConfigureAwait(false);
                var result = new JournalCommandResult(posted.JournalId, journal.RowVersion + 1, "posted", posted.DocumentNumber);
                await idempotency.CompleteAsync(JournalCommandSupport.ToIdempotency(result, 200), ct).ConfigureAwait(false);
                return result;
            },
            cancellationToken);
    }
}
