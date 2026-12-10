using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application;

[Capability("FIN-02")]
public sealed class FiscalPeriodAdministration(ITransactionRunner transactions, IFinanceFoundationStore store, IPermissionService permissions,
    IStepUpVerifier stepUp, IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public static readonly string[] RequiredSubledgers = ["AR", "AP", "INV", "CAS", "AST"];

    public Task<IReadOnlyList<FiscalPeriodDto>> ListPeriodsAsync(Guid? ledgerId, int? fiscalYear, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "1..100.");
        return transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(FinancePermissions.PeriodView, c).ConfigureAwait(false); return await store.ListPeriodsAsync(ledgerId, fiscalYear, limit, c).ConfigureAwait(false); }, ct);
    }

    public Task<FiscalPeriodDto> CreatePeriodAsync(CreateFiscalPeriodCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.LedgerId == Guid.Empty) throw Invalid("ledgerId", "Required.");
        if (cmd.FiscalYear is < 2000 or > 2100) throw Invalid("fiscalYear", "2000..2100.");
        if (cmd.PeriodNo is < 1 or > 16) throw Invalid("periodNo", "1..16.");
        if (cmd.EndDate < cmd.StartDate) throw Invalid("endDate", "endDate < startDate.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.LedgerConfigure, ct).ConfigureAwait(false);
            if (await store.GetLedgerByIdAsync(cmd.LedgerId, ct).ConfigureAwait(false) is null) throw new ErpException(PlatformErrors.NotFound("ledger"));
            if (await store.HasOverlappingPeriodAsync(cmd.LedgerId, cmd.StartDate, cmd.EndDate, ct).ConfigureAwait(false))
                throw new ErpException(new ErpError("fin.period.overlap", ErrorKind.Conflict, "Fiscal period overlaps an existing period in this ledger."));
            var id = ids.NewId();
            var subs = RequiredSubledgers.Select(s => new SubledgerPeriodDto(id, s, "open", null, null, 1)).ToList();
            var dto = new FiscalPeriodDto(id, cmd.LedgerId, cmd.FiscalYear, cmd.PeriodNo, cmd.StartDate, cmd.EndDate, "open", null, null, 1, subs);
            await store.InsertPeriodAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.period.created", "fin.period", dto.Id, "FIN-02", $"{cmd.FiscalYear}-P{cmd.PeriodNo}", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.period", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<FiscalPeriodDto> CloseSubledgerAsync(Guid periodId, string subledger, CancellationToken cancellationToken)
    {
        var sub = (subledger?.Trim() ?? "").ToUpperInvariant();
        if (!RequiredSubledgers.Contains(sub, StringComparer.Ordinal)) throw Invalid("subledger", "AR|AP|INV|CAS|AST.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.PeriodSoftClose, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPeriodAsync(periodId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fiscal period"));
            if (cur.State == "closed") throw new ErpException(new ErpError("fin.period.already_closed", ErrorKind.Conflict, "Period already hard-closed."));
            await store.CloseSubledgerAsync(periodId, sub, actor, clock.UtcNow, ct).ConfigureAwait(false);
            var saved = await store.GetPeriodAsync(periodId, ct).ConfigureAwait(false) ?? cur;
            await audit.WriteAsync(new AuditEntry("fin.period.subledger_closed", "fin.period", periodId, "FIN-02", $"Close {sub}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.period", periodId, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    public Task<FiscalPeriodDto> SoftCloseAsync(Guid periodId, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.PeriodSoftClose, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPeriodAsync(periodId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fiscal period"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State != "open") throw new ErpException(new ErpError("fin.period.invalid_state", ErrorKind.Conflict, "Period must be open."));
            var now = clock.UtcNow;
            await store.UpdatePeriodStateAsync(cur, "soft_closed", actor, now, ct).ConfigureAwait(false);
            var saved = await store.GetPeriodAsync(periodId, ct).ConfigureAwait(false) ?? cur with { State = "soft_closed", ClosedBy = actor, ClosedAt = now, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.period.soft_closed", "fin.period", periodId, "FIN-02", "Soft close", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.period", periodId, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<FiscalPeriodDto> HardCloseAsync(Guid periodId, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.PeriodHardClose, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPeriodAsync(periodId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fiscal period"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State == "closed") throw new ErpException(new ErpError("fin.period.already_closed", ErrorKind.Conflict, "Already closed."));
            var openSubs = cur.Subledgers.Where(s => s.State != "closed").Select(s => s.Subledger).ToList();
            if (openSubs.Count > 0)
                throw new ErpException(new ErpError("fin.period.subledgers_open", ErrorKind.Conflict, $"Subledgers still open: {string.Join(", ", openSubs)}."));
            var now = clock.UtcNow;
            await store.UpdatePeriodStateAsync(cur, "closed", actor, now, ct).ConfigureAwait(false);
            var saved = await store.GetPeriodAsync(periodId, ct).ConfigureAwait(false) ?? cur with { State = "closed", ClosedBy = actor, ClosedAt = now, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.period.hard_closed", "fin.period", periodId, "FIN-02", "Hard close", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.period", periodId, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<PeriodReopenRequestDto>> ListReopenRequestsAsync(Guid? periodId, int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(FinancePermissions.PeriodView, c).ConfigureAwait(false); return await store.ListReopenRequestsAsync(periodId, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<PeriodReopenRequestDto> RequestReopenAsync(RequestPeriodReopenCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.FiscalPeriodId == Guid.Empty) throw Invalid("fiscalPeriodId", "Required.");
        var reason = string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Trim().Length < 3 || cmd.Reason.Trim().Length > 500 ? throw Invalid("reason", "3..500.") : cmd.Reason.Trim();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.PeriodReopenRequest, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var period = await store.GetPeriodAsync(cmd.FiscalPeriodId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fiscal period"));
            if (period.State == "open") throw new ErpException(new ErpError("fin.period.already_open", ErrorKind.Conflict, "Period is already open."));
            var dto = new PeriodReopenRequestDto(ids.NewId(), cmd.FiscalPeriodId, reason, actor, clock.UtcNow, "pending", null, null, false, 1);
            await store.InsertReopenRequestAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.period.reopen_requested", "fin.period", cmd.FiscalPeriodId, "FIN-02", reason, After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.period_reopen", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<PeriodReopenRequestDto> ApproveReopenAsync(Guid requestId, long expectedVersion, Guid sessionId, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.PeriodReopen, ct).ConfigureAwait(false);
            await stepUp.RequireStepUpAsync(sessionId, "fin.period.reopen", ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var req = await store.GetReopenRequestAsync(requestId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("reopen request"));
            if (req.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (req.Status != "pending") throw new ErpException(new ErpError("fin.period.reopen_invalid_state", ErrorKind.Conflict, "Not pending."));
            if (req.RequestedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required (D3/SOD-10)."));
            var period = await store.GetPeriodAsync(req.FiscalPeriodId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fiscal period"));
            var now = clock.UtcNow;
            await store.ApproveReopenRequestAsync(req, period, actor, now, ct).ConfigureAwait(false);
            var saved = await store.GetReopenRequestAsync(requestId, ct).ConfigureAwait(false) ?? req with { Status = "approved", ApprovedBy = actor, ApprovedAt = now, StepUpVerified = true, Version = req.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.period.reopened", "fin.period", req.FiscalPeriodId, "FIN-02", req.Reason, Before: JsonSerializer.SerializeToElement(req), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.period_reopen", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("fin.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "fin.input.invalid", m));
}
