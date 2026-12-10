using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application.CancelJournal;

public sealed record CancelJournalCommand(Guid JournalId, long ExpectedVersion, string Reason);

/// <summary>Hủy chứng từ chưa post có lý do: khóa header FOR UPDATE (source document), kiểm version (If-Match) rồi chuyển state trong domain.</summary>
[Capability("FIN-03")]
public sealed class CancelJournalHandler(
    ITransactionRunner transactions,
    IPermissionService permissions,
    IdempotencyCompletion idempotency,
    IJournalStore journals,
    IAuditWriter audit,
    IExecutionScopeAccessor scope,
    IClock clock)
{
    public Task<JournalCommandResult> HandleAsync(CancelJournalCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return transactions.ExecuteAsync(
            async ct =>
            {
                await permissions.RequireAsync(FinancePermissions.JournalCancel, ct).ConfigureAwait(false);
                if (idempotency.Replay is { } replay)
                {
                    return await JournalCommandSupport.ReplayAsync(journals, replay, ct).ConfigureAwait(false);
                }

                var journal = await journals.LoadForUpdateAsync(command.JournalId, ct).ConfigureAwait(false)
                    ?? throw new ErpException(PlatformErrors.NotFound("journal"));
                journal.EnsureVersion(command.ExpectedVersion);
                journal.Cancel(scope.Current.RequiredUser, command.Reason, clock.UtcNow);

                await audit.WriteAsync(new AuditEntry("finance.journal.cancel", JournalCommandSupport.ResourceType, journal.Id, "FIN-03", journal.Reason, null, JournalCommandSupport.Snapshot(journal)), ct).ConfigureAwait(false);
                var result = JournalCommandSupport.From(journal);
                await idempotency.CompleteAsync(JournalCommandSupport.ToIdempotency(result, 200), ct).ConfigureAwait(false);
                return result;
            },
            cancellationToken);
    }
}
