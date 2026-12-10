using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Cutover.Contracts;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Cutover.Application;

public sealed record CreateCutoverBatchCommand(Guid LedgerId, DateOnly CutoffDate, string SourceHash, string GlTotalDebit, string GlTotalCredit, IReadOnlyList<PostingLine>? GlOpeningLines);
public sealed record AddCutoverDetailCommand(Guid BatchId, string SubledgerKind, string ControlAccountCode, string PartyOrItemRef, string Quantity, string Amount, string CurrencyCode);

public interface ICutoverStore
{
    Task<IReadOnlyList<CutoverBatchDto>> ListBatchesAsync(int limit, CancellationToken ct);
    Task<CutoverBatchDto?> GetBatchAsync(Guid id, CancellationToken ct);
    Task<long> GetLatestRevisionAsync(Guid ledgerId, CancellationToken ct);
    Task InsertBatchAsync(CutoverBatchDto batch, decimal debit, decimal credit, CancellationToken ct);
    Task UpdateBatchAsync(CutoverBatchDto batch, CancellationToken ct);
    Task<IReadOnlyList<CutoverDetailItemDto>> ListDetailsAsync(Guid batchId, CancellationToken ct);
    Task InsertDetailAsync(CutoverDetailItemDto item, decimal qty, decimal amount, CancellationToken ct);
}

[Capability("INT-11")]
public sealed class CutoverAdministration(ITransactionRunner transactions, ICutoverStore store, IPostingService posting,
    IPermissionService permissions, IStepUpVerifier stepUp, IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids,
    IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<CutoverBatchDto>> ListBatchesAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(CutoverPermissions.View, c).ConfigureAwait(false); return await store.ListBatchesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<IReadOnlyList<CutoverDetailItemDto>> ListDetailsAsync(Guid batchId, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(CutoverPermissions.View, c).ConfigureAwait(false); return await store.ListDetailsAsync(batchId, c).ConfigureAwait(false); }, ct);

    public Task<CutoverBatchDto> ImportGlOpeningAsync(CreateCutoverBatchCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.LedgerId == Guid.Empty) throw Invalid("ledgerId", "Required.");
        var hash = Text(cmd.SourceHash, "sourceHash", 128);
        if (!DecimalText.TryParse(cmd.GlTotalDebit, 8, 20, out var dr) || !DecimalText.TryParse(cmd.GlTotalCredit, 8, 20, out var cr)) throw Invalid("glTotalDebit", "Invalid decimal.");
        CutoverRules.EnsureBalanced(dr, cr);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CutoverPermissions.ImportOpening, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var rev = await store.GetLatestRevisionAsync(cmd.LedgerId, ct).ConfigureAwait(false) + 1;
            var batchId = ids.NewId();
            Guid? journalId = null;
            if (cmd.GlOpeningLines is { Count: >= 2 })
            {
                await posting.LockPeriodAsync(cmd.LedgerId, cmd.CutoffDate, ct).ConfigureAwait(false);
                var res = await posting.PostAsync(new PostingRequest(cmd.LedgerId, cmd.CutoffDate, new PostingSourceKey("int.cutover", batchId, rev, "gl_opening"), $"Opening balance cutover rev {rev}", "cutover-v1", cmd.GlOpeningLines), ct).ConfigureAwait(false);
                journalId = res.JournalId;
            }
            var dto = new CutoverBatchDto(batchId, cmd.LedgerId, cmd.CutoffDate, hash, rev, DecimalText.Format(dr), DecimalText.Format(cr), journalId, false, "gl_imported", actor, null, null, null, null, 1);
            await store.InsertBatchAsync(dto, dr, cr, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("int.cutover.gl_imported", "int.cutover", dto.Id, "INT-11", $"GL opening rev {rev}", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "int.cutover", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<CutoverDetailItemDto> AddDetailItemAsync(AddCutoverDetailCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.BatchId == Guid.Empty) throw Invalid("batchId", "Required.");
        if (cmd.SubledgerKind is not ("AR" or "AP" or "INV" or "AST" or "ADV" or "TAX")) throw Invalid("subledgerKind", "Invalid.");
        var accCode = Text(cmd.ControlAccountCode, "controlAccountCode", 32).ToUpperInvariant();
        var itemRef = Text(cmd.PartyOrItemRef, "partyOrItemRef", 128);
        var cur = Text(cmd.CurrencyCode, "currencyCode", 10).ToUpperInvariant();
        if (!DecimalText.TryParse(cmd.Quantity, 8, 20, out var qty) || !DecimalText.TryParse(cmd.Amount, 8, 20, out var amt)) throw Invalid("amount", "Invalid decimal.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CutoverPermissions.ImportOpening, ct).ConfigureAwait(false);
            var batch = await store.GetBatchAsync(cmd.BatchId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("cutover batch"));
            if (batch.Status == "locked") throw new ErpException(new ErpError("int.cutover.locked", ErrorKind.Conflict, "Locked cutover batch."));
            var dto = new CutoverDetailItemDto(ids.NewId(), batch.Id, cmd.SubledgerKind, accCode, itemRef, DecimalText.Format(qty), DecimalText.Format(amt), cur, 1);
            await store.InsertDetailAsync(dto, qty, amt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("int.cutover.detail_added", "int.cutover", batch.Id, "INT-11", $"{cmd.SubledgerKind}/{accCode}", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "int.cutover_detail", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<CutoverBatchDto> ReconcileAsync(Guid batchId, long expectedVersion, IReadOnlyDictionary<string, decimal> glControlBalances, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CutoverPermissions.Reconcile, ct).ConfigureAwait(false);
            var batch = await store.GetBatchAsync(batchId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("cutover batch"));
            if (batch.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (batch.Status == "locked") throw new ErpException(new ErpError("int.cutover.locked", ErrorKind.Conflict, "Locked."));
            var details = await store.ListDetailsAsync(batchId, ct).ConfigureAwait(false);
            var parsed = details.Select(d => (d.ControlAccountCode, DecimalText.TryParse(d.Amount, 8, 20, out var a) ? a : 0m)).ToList();
            var checks = CutoverRules.EvaluateReconciliation(glControlBalances, parsed);
            if (checks.Any(c => !c.Matched))
                throw new ErpException(new ErpError("int.cutover.control_mismatch", ErrorKind.Conflict, "Subledger details do not reconcile with GL controls (Q9/VN-F03)."));
            var next = batch with { Reconciled = true, Status = "reconciled" };
            await store.UpdateBatchAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetBatchAsync(batchId, ct).ConfigureAwait(false) ?? next with { Version = batch.Version + 1 };
            await audit.WriteAsync(new AuditEntry("int.cutover.reconciled", "int.cutover", batchId, "INT-11", "Reconciled", After: JsonSerializer.SerializeToElement(checks)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "int.cutover", batchId, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<CutoverBatchDto> ApproveAsync(Guid batchId, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CutoverPermissions.Approve, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var batch = await store.GetBatchAsync(batchId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("cutover batch"));
            if (batch.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (!batch.Reconciled || batch.Status != "reconciled") throw new ErpException(new ErpError("int.cutover.not_reconciled", ErrorKind.Conflict, "Must reconcile first."));
            if (batch.PreparedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            var next = batch with { Status = "approved", ApprovedBy = actor };
            await store.UpdateBatchAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetBatchAsync(batchId, ct).ConfigureAwait(false) ?? next with { Version = batch.Version + 1 };
            await audit.WriteAsync(new AuditEntry("int.cutover.approved", "int.cutover", batchId, "INT-11", "Approved"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "int.cutover", batchId, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<CutoverBatchDto> LockAsync(Guid batchId, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CutoverPermissions.Lock, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var batch = await store.GetBatchAsync(batchId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("cutover batch"));
            if (batch.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (batch.Status != "approved") throw new ErpException(new ErpError("int.cutover.not_approved", ErrorKind.Conflict, "Must approve before lock."));
            var next = batch with { Status = "locked", LockedBy = actor, LockedAt = clock.UtcNow };
            await store.UpdateBatchAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetBatchAsync(batchId, ct).ConfigureAwait(false) ?? next with { Version = batch.Version + 1 };
            await audit.WriteAsync(new AuditEntry("int.cutover.locked", "int.cutover", batchId, "INT-11", "Locked"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "int.cutover", batchId, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<CutoverBatchDto> UnlockAsync(Guid batchId, long expectedVersion, string reason, Guid sessionId, CancellationToken cancellationToken)
    {
        var clean = Text(reason, "reason", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CutoverPermissions.Unlock, ct).ConfigureAwait(false);
            await stepUp.RequireStepUpAsync(sessionId, "int.cutover.unlock", ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var batch = await store.GetBatchAsync(batchId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("cutover batch"));
            if (batch.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (batch.Status != "locked") throw new ErpException(new ErpError("int.cutover.not_locked", ErrorKind.Conflict, "Not locked."));
            if (batch.LockedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent unlock required (SOD-10)."));
            var next = batch with { Status = "reconciled", UnlockReason = clean };
            await store.UpdateBatchAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetBatchAsync(batchId, ct).ConfigureAwait(false) ?? next with { Version = batch.Version + 1 };
            await audit.WriteAsync(new AuditEntry("int.cutover.unlocked", "int.cutover", batchId, "INT-11", clean), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "int.cutover", batchId, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("int.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "int.cutover.invalid", m));
}
