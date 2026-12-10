using System.Globalization;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Finance.Domain;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Configuration;
using Erp.Core.Platform.Numbering;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application.Posting;

/// <summary>Kỳ đã khóa FOR SHARE trong từng transaction (attempt) — PostAsync từ chối nếu caller bỏ qua bước khóa kỳ.</summary>
public sealed class PostingLockState
{
    private readonly List<(Guid TransactionId, PeriodLock Lock)> _locks = [];

    public void Add(Guid transactionId, PeriodLock periodLock) => _locks.Add((transactionId, periodLock));

    public PeriodLock Require(Guid transactionId, Guid ledgerId, DateOnly postingDate)
        => _locks.FirstOrDefault(l => l.TransactionId == transactionId && l.Lock.LedgerId == ledgerId
                && l.Lock.StartDate <= postingDate && l.Lock.EndDate >= postingDate).Lock
            ?? throw new ErpException(FinanceErrors.PeriodNotLocked());
}

/// <summary>
/// Posting engine dùng chung (FIN-03/04/06). Thứ tự trong transaction: kỳ FOR SHARE (LockPeriodAsync) → [caller khóa source]
/// → source registry → kiểm account/dimension/cân bằng → balance delta → outbox → numbering counter (lock cuối) → seal → audit.
/// </summary>
[Capability("FIN-04")]
public sealed class PostingService(
    ILedgerStore ledgers,
    IJournalStore journals,
    IUnitOfWork unitOfWork,
    ITransactionRunner transactions,
    JournalLineFactory lineFactory,
    PostingLockState lockState,
    IPermissionService permissions,
    IOutboxWriter outbox,
    INumberingService numbering,
    IConfigRegistry config,
    IAuditWriter audit,
    IExecutionScopeAccessor scopeAccessor,
    IIdGenerator ids,
    IClock clock) : IPostingService
{
    public const string NumberingDocType = "FIN.GL";

    public async Task<PeriodLock> LockPeriodAsync(Guid ledgerId, DateOnly postingDate, CancellationToken cancellationToken)
    {
        var period = await ledgers.LockPeriodForShareAsync(ledgerId, postingDate, cancellationToken).ConfigureAwait(false)
            ?? throw new ErpException(FinanceErrors.PeriodNotFound());
        await EnsurePeriodWritableAsync(period, cancellationToken).ConfigureAwait(false);
        lockState.Add(transactions.CurrentTransactionId, period);
        return period;
    }

    /// <summary>FIN-04: tạo + post journal tự động từ subledger; source/version trùng trả journal cũ (không ghi lần hai).</summary>
    public async Task<PostingResult> PostAsync(PostingRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var period = lockState.Require(transactions.CurrentTransactionId, request.LedgerId, request.PostingDate);
        var ledger = await RequireLedgerAsync(request.LedgerId, cancellationToken).ConfigureAwait(false);

        var journalId = ids.NewId();
        var registration = await journals.RegisterSourceAsync(request.Source, ledger.Id, journalId, request.PostingDate, cancellationToken).ConfigureAwait(false);
        if (!registration.IsNew)
        {
            var existing = await journals.GetHeaderAsync(registration.JournalId, cancellationToken).ConfigureAwait(false);
            return new PostingResult(registration.JournalId, existing?.DocumentNumber ?? string.Empty, AlreadyPosted: true);
        }

        var lines = await lineFactory.BuildAsync(ledger, request.Lines, cancellationToken).ConfigureAwait(false);
        var journal = Journal.Create(
            journalId,
            scopeAccessor.Current,
            ledger.Id,
            period.FiscalPeriodId,
            request.PostingDate,
            JournalType.Automatic,
            new Currency(ledger.FunctionalCurrency, ledger.FunctionalScale),
            request.Description,
            request.Source.SourceType,
            request.PolicyVersion,
            lines,
            clock.UtcNow);
        journal.EnsureCanPost(scopeAccessor.Current.RequiredUser, journal.RowVersion);
        journals.Add(journal);

        // Header (approved) + lines phải có trong DB trước khi ghi delta/seal; line guard khóa header trong trigger.
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await SealAsync(journal, ledger, "FIN-04", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// FIN-03/06: post journal đã approved. Caller đã gọi <see cref="LockPeriodAsync"/>, khóa header FOR UPDATE và
    /// <see cref="Journal.EnsureCanPost"/> (SoD + version).
    /// </summary>
    public async Task<PostingResult> PostApprovedAsync(Journal journal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(journal);
        _ = lockState.Require(transactions.CurrentTransactionId, journal.LedgerId, journal.PostingDate);
        var ledger = await RequireLedgerAsync(journal.LedgerId, cancellationToken).ConfigureAwait(false);

        var source = journal.JournalType == JournalType.Reversal
            ? new PostingSourceKey("finance.journal", journal.ReversalOfJournalId!.Value, 1, "reversal")
            : new PostingSourceKey("finance.manual_journal", journal.Id, 1, "post");
        var registration = await journals.RegisterSourceAsync(source, ledger.Id, journal.Id, journal.PostingDate, cancellationToken).ConfigureAwait(false);
        if (!registration.IsNew)
        {
            throw new ErpException(FinanceErrors.DuplicateSource());
        }

        var capability = journal.JournalType == JournalType.Reversal ? "FIN-06" : "FIN-03";
        return await SealAsync(journal, ledger, capability, cancellationToken).ConfigureAwait(false);
    }

    private async Task<PostingResult> SealAsync(Journal journal, LedgerInfo ledger, string capabilityId, CancellationToken cancellationToken)
    {
        var actor = scopeAccessor.Current.RequiredUser;
        journal.EnsureBalanced();
        await ValidateAccountsAsync(journal, cancellationToken).ConfigureAwait(false);
        var series = await config.GetEffectiveAsync(FinanceConfigKeys.JournalNumberSeries, cancellationToken).ConfigureAwait(false);

        await journals.AppendBalanceDeltasAsync(journal, cancellationToken).ConfigureAwait(false);

        var payload = JsonSerializer.SerializeToElement(
            new
            {
                journalId = journal.Id,
                ledgerId = ledger.Id,
                postingDate = journal.PostingDate,
                journalType = journal.JournalType.ToString().ToLowerInvariant(),
                reversalOfJournalId = journal.ReversalOfJournalId,
                currency = ledger.FunctionalCurrency,
                totalDebit = DecimalText.Format(journal.TotalDebit),
            },
            ConfigJson.Options);
        await outbox.AppendAsync(
            new IntegrationEvent(FinanceEventTypes.JournalPosted, 1, journal.CompanyId, FinanceEventTypes.JournalAggregate, journal.Id, journal.RowVersion + 1, payload),
            cancellationToken).ConfigureAwait(false);

        // Lock cuối cùng theo ARCH-TXN-05: counter số chứng từ giữ khóa ngắn nhất.
        var number = await numbering.NextAsync(
            new NumberingRequest(NumberingDocType, series, journal.PostingDate.Year.ToString(CultureInfo.InvariantCulture)),
            cancellationToken).ConfigureAwait(false);
        var postedAt = clock.UtcNow;
        await journals.SealAsync(journal.Id, number.Formatted, actor.Value, postedAt, cancellationToken).ConfigureAwait(false);

        await audit.WriteAsync(
            new AuditEntry(
                "finance.journal.post",
                "finance.journal",
                journal.Id,
                capabilityId,
                journal.Reason,
                After: JsonSerializer.SerializeToElement(
                    new { documentNumber = number.Formatted, totalDebit = DecimalText.Format(journal.TotalDebit), postedAt },
                    ConfigJson.Options)),
            cancellationToken).ConfigureAwait(false);

        return new PostingResult(journal.Id, number.Formatted, AlreadyPosted: false);
    }

    private async Task ValidateAccountsAsync(Journal journal, CancellationToken cancellationToken)
    {
        var accountIds = journal.Lines.Select(l => l.AccountId).Distinct().ToList();
        var accounts = await ledgers.GetAccountsAsync(accountIds, cancellationToken).ConfigureAwait(false);
        var setIds = journal.Lines.Where(l => l.DimensionSetId is not null).Select(l => l.DimensionSetId!.Value).Distinct().ToList();
        var setTypes = await ledgers.GetDimensionSetTypesAsync(setIds, cancellationToken).ConfigureAwait(false);

        foreach (var line in journal.Lines)
        {
            if (!accounts.TryGetValue(line.AccountId, out var account) || !account.IsUsableOn(journal.PostingDate))
            {
                throw new ErpException(FinanceErrors.AccountNotPostable(line.LineNo));
            }

            IReadOnlyCollection<Guid> present = line.DimensionSetId is { } setId && setTypes.TryGetValue(setId, out var types) ? types : [];
            if (account.RequiredDimensionTypeIds.Any(required => !present.Contains(required)))
            {
                throw new ErpException(FinanceErrors.DimensionRequired(line.LineNo));
            }
        }
    }

    private async Task EnsurePeriodWritableAsync(PeriodLock period, CancellationToken cancellationToken)
    {
        switch (period.State)
        {
            case "open":
                return;
            case "soft_closed" when await permissions.HasAsync(FinancePermissions.PeriodAdjustInSoftClose, cancellationToken).ConfigureAwait(false):
                return;
            default:
                throw new ErpException(FinanceErrors.PeriodClosed());
        }
    }

    private async Task<LedgerInfo> RequireLedgerAsync(Guid ledgerId, CancellationToken cancellationToken)
    {
        var ledger = await ledgers.GetLedgerAsync(ledgerId, cancellationToken).ConfigureAwait(false);
        return ledger is { State: "active" } ? ledger : throw new ErpException(FinanceErrors.LedgerNotFound());
    }
}
