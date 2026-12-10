using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application;

[Capability("FIN-04")]
[Capability("FIN-05")]
[Capability("FIN-08")]
[Capability("FIN-09")]
public sealed class FinanceOperationsService(ITransactionRunner transactions, IFinanceExtendedStore store, IPostingService posting,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<PostingMappingRuleDto>> ListMappingsAsync(string? regimeId, int limit, CancellationToken ct)
        => ReadAsync(FinancePermissions.PostingView, c => store.ListMappingsAsync(regimeId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<PostingMappingRuleDto> CreateMappingAsync(string eventType, string regimeId, string debitRole, string creditRole, string? taxRole, string description, CancellationToken cancellationToken)
    {
        if (regimeId is not ("TT99" or "TT133" or "TT58")) throw Invalid("regimeId", "TT99|TT133|TT58.");
        var et = Text(eventType, "eventType", 80); var dr = Text(debitRole, "debitRole", 80); var cr = Text(creditRole, "creditRole", 80); var desc = Text(description, "description", 300);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.PostingMappingConfigure, ct).ConfigureAwait(false);
            var dto = new PostingMappingRuleDto(ids.NewId(), et, regimeId, 1, dr, cr, taxRole?.Trim(), desc, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertMappingAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.posting_mapping.created", "fin.posting_mapping", dto.Id, "FIN-04", desc, After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.posting_mapping", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<PostingMappingRuleDto> ApproveMappingAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.PostingMappingApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetMappingAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("posting mapping"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "draft") throw new ErpException(new ErpError("fin.mapping.invalid_state", ErrorKind.Conflict, "Not draft."));
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            if (cur.RegimeId == "TT58") throw new ErpException(new ErpError("LEGAL_BINDING_NOT_APPROVED", ErrorKind.Conflict, "TT58 statutory mapping approval blocked until legal binding verified."));
            await store.ActivateMappingAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetMappingAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "active", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.posting_mapping.approved", "fin.posting_mapping", id, "FIN-04", "Approved"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.posting_mapping", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<RecurringTemplateDto>> ListRecurringAsync(int limit, CancellationToken ct)
        => ReadAsync(FinancePermissions.RecurringView, c => store.ListRecurringAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<RecurringTemplateDto> CreateRecurringAsync(string code, string name, Guid ledgerId, string frequency, bool autoReverse, DateOnly nextRunDate, string linesJson, string policyVersion, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty) throw Invalid("ledgerId", "Required.");
        if (frequency is not ("monthly" or "quarterly")) throw Invalid("frequency", "monthly|quarterly.");
        var c = Text(code, "code", 32).ToUpperInvariant(); var n = Text(name, "name", 200);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.RecurringCreate, ct).ConfigureAwait(false);
            var dto = new RecurringTemplateDto(ids.NewId(), c, n, ledgerId, frequency, autoReverse, nextRunDate, string.IsNullOrWhiteSpace(linesJson) ? "[]" : linesJson, Text(policyVersion, "policyVersion", 64), "draft", null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertRecurringAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.recurring.created", "fin.recurring", dto.Id, "FIN-05", n, After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.recurring", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<RecurringTemplateDto> ApproveRecurringAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.RecurringApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetRecurringAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("recurring template"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            await store.UpdateRecurringStatusAsync(cur, "approved", actor, cur.LastRunPeriodKey, ct).ConfigureAwait(false);
            var saved = await store.GetRecurringAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "approved", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.recurring.approved", "fin.recurring", id, "FIN-05", "Approved"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.recurring", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<PostingResult> RunRecurringAsync(Guid id, DateOnly postingDate, string periodKey, IReadOnlyList<PostingLine> lines, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.RecurringRun, ct).ConfigureAwait(false);
            var tpl = await store.GetRecurringAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("recurring template"));
            if (tpl.Status != "approved") throw new ErpException(new ErpError("fin.recurring.not_approved", ErrorKind.Conflict, "Must be approved."));
            await posting.LockPeriodAsync(tpl.LedgerId, postingDate, ct).ConfigureAwait(false);
            var res = await posting.PostAsync(new PostingRequest(tpl.LedgerId, postingDate, new PostingSourceKey("fin.recurring", tpl.Id, tpl.Version, $"run:{periodKey}"), $"Recurring {tpl.Code} ({periodKey})", tpl.PolicyVersion, lines), ct).ConfigureAwait(false);
            if (!res.AlreadyPosted) await store.UpdateRecurringStatusAsync(tpl, tpl.Status, tpl.ApprovedBy, periodKey, ct).ConfigureAwait(false);
            return res;
        }, cancellationToken);

    public Task<IReadOnlyList<CashflowPolicyDto>> ListCashflowPoliciesAsync(Guid? ledgerId, CancellationToken ct)
        => ReadAsync(FinancePermissions.CashflowView, c => store.ListCashflowPoliciesAsync(ledgerId, c), ct);

    public Task<CashflowPolicyDto> ProposeCashflowPolicyAsync(Guid ledgerId, string method, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty) throw Invalid("ledgerId", "Required.");
        if (method is not ("direct" or "indirect")) throw Invalid("method", "direct|indirect.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.CashflowConfigure, ct).ConfigureAwait(false);
            var dto = new CashflowPolicyDto(ids.NewId(), ledgerId, method, 1, "pending_approval", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertCashflowPolicyAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.cashflow.proposed", "fin.cashflow", dto.Id, "FIN-08", method), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.cashflow", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<FxRevaluationRunDto>> ListFxRevalsAsync(Guid? ledgerId, int limit, CancellationToken ct)
        => ReadAsync(FinancePermissions.FxRevalView, c => store.ListFxRevalsAsync(ledgerId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<FxRevaluationRunDto> PreviewFxRevalAsync(Guid ledgerId, Guid periodId, DateOnly revalDate, string currency, string buyRateText, string sellRateText, string postingMode, IReadOnlyList<FxMonetaryItem> items, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || periodId == Guid.Empty) throw Invalid("ledgerId", "Required.");
        if (!DecimalText.TryParse(buyRateText, 12, 20, out var buy) || !DecimalText.TryParse(sellRateText, 12, 20, out var sell)) throw Invalid("rate", "Invalid.");
        if (postingMode is not ("via_413" or "direct_515_635")) throw Invalid("postingMode", "via_413|direct_515_635.");
        var (_, net) = FinanceExtendedMath.ComputeFxRevaluation(items, buy, sell, 0);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.FxRevalRun, ct).ConfigureAwait(false);
            var dto = new FxRevaluationRunDto(ids.NewId(), ledgerId, periodId, revalDate, currency.Trim().ToUpperInvariant(), DecimalText.Format(buy), DecimalText.Format(sell), postingMode, DecimalText.Format(net), "preview", null, null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertFxRevalAsync(dto, buy, sell, net, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.fx_reval.previewed", "fin.fx_reval", dto.Id, "FIN-09", $"Net {DecimalText.Format(net)}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.fx_reval", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<FxRevaluationRunDto> PostFxRevalAsync(Guid id, long expectedVersion, IReadOnlyList<PostingLine> lines, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.FxRevalPost, ct).ConfigureAwait(false);
            var cur = await store.GetFxRevalAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fx revaluation"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "preview") throw new ErpException(new ErpError("fin.fx_reval.invalid_state", ErrorKind.Conflict, "Already posted."));
            await posting.LockPeriodAsync(cur.LedgerId, cur.RevalDate, ct).ConfigureAwait(false);
            var res = await posting.PostAsync(new PostingRequest(cur.LedgerId, cur.RevalDate, new PostingSourceKey("fin.fx_reval", cur.Id, cur.Version, cur.PostingMode), $"FX Reval {cur.CurrencyCode}", "fx-v1", lines), ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            await store.MarkFxRevalPostedAsync(cur, res.JournalId, null, actor, ct).ConfigureAwait(false);
            var saved = await store.GetFxRevalAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "posted", JournalId = res.JournalId, PostedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.fx_reval.posted", "fin.fx_reval", id, "FIN-09", $"Journal {res.DocumentNumber}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.fx_reval", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("fin.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "fin.input.invalid", m));
}
