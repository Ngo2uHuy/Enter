using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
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

namespace Erp.Core.Modules.Finance.Application.CreateManualJournal;

public sealed record CreateManualJournalCommand(
    Guid LedgerId,
    DateOnly PostingDate,
    string Description,
    string? Reference,
    string PolicyVersion,
    IReadOnlyList<PostingLine> Lines);

public static class CreateManualJournalValidator
{
    public static void Validate(CreateManualJournalCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var errors = new List<FieldError>();
        if (command.LedgerId == Guid.Empty)
        {
            errors.Add(new FieldError("ledgerId", "platform.validation.required", "Bắt buộc ledger."));
        }

        JournalCommandSupport.ValidateText(command.Description, "description", 500, required: true, errors);
        JournalCommandSupport.ValidateText(command.Reference, "reference", 100, required: false, errors);
        JournalCommandSupport.ValidateText(command.PolicyVersion, "policyVersion", 50, required: true, errors);
        JournalCommandSupport.ValidateLines(command.Lines, errors);
        JournalCommandSupport.ThrowIfAny(errors);
    }
}

/// <summary>
/// TEMPLATE slice (FIN-03 tạo draft): validate (không side effect) → transaction → quyền → replay idempotency →
/// đọc master/kỳ → domain → audit → hoàn tất idempotency cùng transaction.
/// </summary>
[Capability("FIN-03")]
public sealed class CreateManualJournalHandler(
    ITransactionRunner transactions,
    IPermissionService permissions,
    IdempotencyCompletion idempotency,
    IJournalStore journals,
    ILedgerStore ledgers,
    JournalLineFactory lineFactory,
    IAuditWriter audit,
    IExecutionScopeAccessor scope,
    IIdGenerator ids,
    IClock clock)
{
    public Task<JournalCommandResult> HandleAsync(CreateManualJournalCommand command, CancellationToken cancellationToken)
    {
        CreateManualJournalValidator.Validate(command);
        return transactions.ExecuteAsync(
            async ct =>
            {
                await permissions.RequireAsync(FinancePermissions.JournalCreate, ct).ConfigureAwait(false);
                if (idempotency.Replay is { } replay)
                {
                    return await JournalCommandSupport.ReplayAsync(journals, replay, ct).ConfigureAwait(false);
                }

                var ledger = await ledgers.GetLedgerAsync(command.LedgerId, ct).ConfigureAwait(false);
                if (ledger is not { State: "active" })
                {
                    throw new ErpException(FinanceErrors.LedgerNotFound());
                }

                var period = await ledgers.FindPeriodAsync(ledger.Id, command.PostingDate, ct).ConfigureAwait(false)
                    ?? throw new ErpException(FinanceErrors.PeriodNotFound());
                if (period.State == "closed")
                {
                    throw new ErpException(FinanceErrors.PeriodClosed());
                }

                var lines = await lineFactory.BuildAsync(ledger, command.Lines, ct).ConfigureAwait(false);
                var journal = Journal.Create(
                    ids.NewId(),
                    scope.Current,
                    ledger.Id,
                    period.FiscalPeriodId,
                    command.PostingDate,
                    JournalType.Manual,
                    new Currency(ledger.FunctionalCurrency, ledger.FunctionalScale),
                    command.Description.Trim(),
                    command.Reference,
                    command.PolicyVersion,
                    lines,
                    clock.UtcNow);
                journals.Add(journal);

                await audit.WriteAsync(new AuditEntry("finance.journal.create", JournalCommandSupport.ResourceType, journal.Id, "FIN-03", After: JournalCommandSupport.Snapshot(journal)), ct).ConfigureAwait(false);
                var result = JournalCommandSupport.From(journal);
                await idempotency.CompleteAsync(JournalCommandSupport.ToIdempotency(result, 201), ct).ConfigureAwait(false);
                return result;
            },
            cancellationToken);
    }
}
