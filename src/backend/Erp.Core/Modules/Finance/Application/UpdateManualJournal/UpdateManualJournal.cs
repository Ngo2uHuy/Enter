using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Application.Posting;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Finance.Domain;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application.UpdateManualJournal;

/// <summary>PATCH draft: allowlist description/reference/lines; ledger và posting date cố định sau khi tạo.</summary>
public sealed record UpdateManualJournalCommand(Guid JournalId, long ExpectedVersion, string Description, string? Reference, IReadOnlyList<PostingLine> Lines);

[Capability("FIN-03")]
public sealed class UpdateManualJournalHandler(
    ITransactionRunner transactions,
    IPermissionService permissions,
    IdempotencyCompletion idempotency,
    IJournalStore journals,
    ILedgerStore ledgers,
    JournalLineFactory lineFactory,
    IAuditWriter audit,
    IClock clock)
{
    public Task<JournalCommandResult> HandleAsync(UpdateManualJournalCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var errors = new List<FieldError>();
        JournalCommandSupport.ValidateText(command.Description, "description", 500, required: true, errors);
        JournalCommandSupport.ValidateText(command.Reference, "reference", 100, required: false, errors);
        JournalCommandSupport.ValidateLines(command.Lines, errors);
        JournalCommandSupport.ThrowIfAny(errors);

        return transactions.ExecuteAsync(
            async ct =>
            {
                await permissions.RequireAsync(FinancePermissions.JournalEdit, ct).ConfigureAwait(false);
                if (idempotency.Replay is { } replay)
                {
                    return await JournalCommandSupport.ReplayAsync(journals, replay, ct).ConfigureAwait(false);
                }

                var journal = await journals.LoadForUpdateAsync(command.JournalId, ct).ConfigureAwait(false)
                    ?? throw new ErpException(PlatformErrors.NotFound("journal"));
                var ledger = await ledgers.GetLedgerAsync(journal.LedgerId, ct).ConfigureAwait(false)
                    ?? throw new ErpException(FinanceErrors.LedgerNotFound());
                var lines = await lineFactory.BuildAsync(ledger, command.Lines, ct).ConfigureAwait(false);
                var before = JournalCommandSupport.Snapshot(journal);
                journal.UpdateDraft(command.Description.Trim(), command.Reference, lines, command.ExpectedVersion, clock.UtcNow);

                await audit.WriteAsync(new AuditEntry("finance.journal.edit", JournalCommandSupport.ResourceType, journal.Id, "FIN-03", null, before, JournalCommandSupport.Snapshot(journal)), ct).ConfigureAwait(false);
                var result = JournalCommandSupport.From(journal);
                await idempotency.CompleteAsync(JournalCommandSupport.ToIdempotency(result, 200), ct).ConfigureAwait(false);
                return result;
            },
            cancellationToken);
    }
}
