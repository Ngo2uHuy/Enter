using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Finance.Domain;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application.ReverseJournal;

/// <summary>FIN-06: đề xuất bút toán đảo; PostingDate mặc định ngày gốc, phải thuộc kỳ còn mở.</summary>
public sealed record ReverseJournalCommand(Guid OriginalJournalId, DateOnly? PostingDate, string Reason);

/// <summary>
/// Tạo journal đảo ở trạng thái submitted (lý do + tham chiếu gốc), sau đó đi approve → post như journal tay.
/// Bản posted gốc giữ nguyên; source registry (purpose reversal) + unique index chặn đảo hai lần.
/// </summary>
[Capability("FIN-06")]
public sealed class ReverseJournalHandler(
    ITransactionRunner transactions,
    IPermissionService permissions,
    IdempotencyCompletion idempotency,
    IJournalStore journals,
    ILedgerStore ledgers,
    IAuditWriter audit,
    IExecutionScopeAccessor scope,
    IIdGenerator ids,
    IClock clock)
{
    public Task<JournalCommandResult> HandleAsync(ReverseJournalCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var errors = new List<FieldError>();
        JournalCommandSupport.ValidateText(command.Reason, "reason", 500, required: true, errors);
        JournalCommandSupport.ThrowIfAny(errors);

        return transactions.ExecuteAsync(
            async ct =>
            {
                await permissions.RequireAsync(FinancePermissions.JournalReverse, ct).ConfigureAwait(false);
                if (idempotency.Replay is { } replay)
                {
                    return await JournalCommandSupport.ReplayAsync(journals, replay, ct).ConfigureAwait(false);
                }

                var original = await journals.LoadAsync(command.OriginalJournalId, ct).ConfigureAwait(false)
                    ?? throw new ErpException(PlatformErrors.NotFound("journal"));
                if (await journals.HasActiveReversalAsync(original.Id, ct).ConfigureAwait(false))
                {
                    throw new ErpException(FinanceErrors.AlreadyReversed());
                }

                var postingDate = command.PostingDate ?? original.PostingDate;
                var period = await ledgers.FindPeriodAsync(original.LedgerId, postingDate, ct).ConfigureAwait(false)
                    ?? throw new ErpException(FinanceErrors.PeriodNotFound());
                if (period.State == "closed")
                {
                    throw new ErpException(FinanceErrors.PeriodClosed());
                }

                var reversal = Journal.CreateReversal(ids.NewId(), original, scope.Current, period.FiscalPeriodId, postingDate, command.Reason, clock.UtcNow);
                journals.Add(reversal);

                await audit.WriteAsync(new AuditEntry("finance.journal.reverse", JournalCommandSupport.ResourceType, reversal.Id, "FIN-06", reversal.Reason, null, JournalCommandSupport.Snapshot(reversal)), ct).ConfigureAwait(false);
                var result = JournalCommandSupport.From(reversal);
                await idempotency.CompleteAsync(JournalCommandSupport.ToIdempotency(result, 201), ct).ConfigureAwait(false);
                return result;
            },
            cancellationToken);
    }
}
