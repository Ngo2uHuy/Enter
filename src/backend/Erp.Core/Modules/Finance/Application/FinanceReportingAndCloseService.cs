using System.Security.Cryptography;
using System.Text;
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
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application;

[Capability("FIN-17")]
[Capability("FIN-18")]
[Capability("FIN-19")]
[Capability("FIN-20")]
[Capability("FIN-21")]
public sealed class FinanceReportingAndCloseService(ITransactionRunner transactions, IFinanceExtendedStore store, IPostingService posting,
    IPermissionService permissions, IStepUpVerifier stepUp, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<StatutoryReportRunDto>> ListStatutoryReportsAsync(string? regimeId, int limit, CancellationToken ct)
        => ReadAsync(FinancePermissions.StatutoryView, c => store.ListStatutoryReportsAsync(regimeId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<StatutoryReportRunDto> GenerateStatutoryReportAsync(Guid ledgerId, string regimeId, string reportRole, int fiscalYear, DateOnly fromDate, DateOnly toDate, string policyVersion, string payloadJson, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty) throw Invalid("ledgerId", "Required.");
        if (regimeId is not ("TT99" or "TT133" or "TT58")) throw Invalid("regimeId", "TT99|TT133|TT58.");
        if (reportRole is not ("balance_sheet" or "income_statement" or "cashflow_direct" or "cashflow_indirect" or "general_journal" or "notes")) throw Invalid("reportRole", "Invalid.");
        if (regimeId == "TT58")
            throw new ErpException(new ErpError("LEGAL_BINDING_NOT_APPROVED", ErrorKind.Conflict, "TT58 statutory report form/numeric binding is legal_binding_pending (VN-F06)."));
        if (toDate < fromDate) throw Invalid("toDate", "toDate < fromDate.");
        var payload = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson;
        var sha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{regimeId}|{reportRole}|{fiscalYear}|{fromDate:O}|{toDate:O}|{payload}")));
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.StatutoryGenerate, ct).ConfigureAwait(false);
            var dto = new StatutoryReportRunDto(ids.NewId(), ledgerId, regimeId, reportRole, fiscalYear, fromDate, toDate, Text(policyVersion, "policyVersion", 64), sha, payload, "generated", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertStatutoryReportAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.statutory.generated", "fin.statutory", dto.Id, "FIN-17", $"{regimeId}/{reportRole}", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.statutory", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<StatutoryReportRunDto> ApproveStatutoryReportAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.StatutoryApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetStatutoryReportAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("statutory report"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.GeneratedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            await store.ApproveStatutoryReportAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetStatutoryReportAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "approved", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.statutory.approved", "fin.statutory", id, "FIN-17", "Approved"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.statutory", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<ClosingEntryRunDto>> ListClosingRunsAsync(Guid? ledgerId, int limit, CancellationToken ct)
        => ReadAsync(FinancePermissions.ClosingEntryPreview, c => store.ListClosingRunsAsync(ledgerId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<ClosingEntryRunDto> PreviewClosingAsync(Guid ledgerId, Guid periodId, string closingKind, decimal netResult, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || periodId == Guid.Empty) throw Invalid("ledgerId", "Required.");
        if (closingKind is not ("period_pl" or "year_end_transfer")) throw Invalid("closingKind", "period_pl|year_end_transfer.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.ClosingEntryPreview, ct).ConfigureAwait(false);
            var dto = new ClosingEntryRunDto(ids.NewId(), ledgerId, periodId, closingKind, DecimalText.Format(netResult), "preview", null, scopes.Current.RequiredUser.Value, null, null, 1);
            await store.InsertClosingRunAsync(dto, netResult, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.closing.previewed", "fin.closing", dto.Id, "FIN-18", closingKind), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.closing", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<ClosingEntryRunDto> PostClosingAsync(Guid runId, long expectedVersion, DateOnly postingDate, IReadOnlyList<PostingLine> lines, Guid sessionId, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.ClosingEntryPost, ct).ConfigureAwait(false);
            var cur = await store.GetClosingRunAsync(runId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("closing run"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "preview") throw new ErpException(new ErpError("fin.closing.invalid_state", ErrorKind.Conflict, "Already posted."));
            if (cur.ClosingKind == "year_end_transfer") await stepUp.RequireStepUpAsync(sessionId, "fin.closing_entry.post", ct).ConfigureAwait(false);
            await posting.LockPeriodAsync(cur.LedgerId, postingDate, ct).ConfigureAwait(false);
            var res = await posting.PostAsync(new PostingRequest(cur.LedgerId, postingDate, new PostingSourceKey("fin.closing", cur.Id, cur.Version, cur.ClosingKind), $"Closing {cur.ClosingKind}", "close-v1", lines), ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            await store.MarkClosingPostedAsync(cur, res.JournalId, actor, cur.ClosingKind == "year_end_transfer" ? actor : null, ct).ConfigureAwait(false);
            var saved = await store.GetClosingRunAsync(runId, ct).ConfigureAwait(false) ?? cur with { Status = "posted", JournalId = res.JournalId, PostedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.closing.posted", "fin.closing", runId, "FIN-18", $"Journal {res.DocumentNumber}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.closing", runId, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<InterbranchTransactionDto>> ListInterbranchAsync(int limit, CancellationToken ct)
        => ReadAsync(FinancePermissions.BranchLedgerView, c => store.ListInterbranchAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<InterbranchTransactionDto> CreateInterbranchAsync(Guid sourceBranchId, Guid targetBranchId, Guid ledgerId, DateOnly postingDate, string txKind, string amountText, string currency, CancellationToken cancellationToken)
    {
        if (sourceBranchId == Guid.Empty || targetBranchId == Guid.Empty || sourceBranchId == targetBranchId) throw Invalid("targetBranchId", "Distinct branches required.");
        if (txKind is not ("capital_allocation" or "expense_allocation" or "inventory_transfer" or "cash_on_behalf")) throw Invalid("txKind", "Invalid.");
        if (!DecimalText.TryParse(amountText, 8, 20, out var amt) || amt <= 0m) throw Invalid("amount", "> 0.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.BranchLedgerPost, ct).ConfigureAwait(false);
            var dto = new InterbranchTransactionDto(ids.NewId(), sourceBranchId, targetBranchId, ledgerId, postingDate, txKind, DecimalText.Format(amt), currency.Trim().ToUpperInvariant(), null, null, false, "posted", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertInterbranchAsync(dto, amt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.interbranch.created", "fin.interbranch", dto.Id, "FIN-19", txKind), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.interbranch", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<InterbranchTransactionDto> ReconcileInterbranchAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.InterbranchApprove, ct).ConfigureAwait(false);
            var cur = await store.GetInterbranchAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("interbranch transaction"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            await store.ReconcileInterbranchAsync(cur, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            var saved = await store.GetInterbranchAsync(id, ct).ConfigureAwait(false) ?? cur with { Reconciled = true, Status = "reconciled", Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("fin.interbranch.reconciled", "fin.interbranch", id, "FIN-19", "136/336 matched"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.interbranch", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<ReportTranslationRunDto>> ListTranslationsAsync(Guid? ledgerId, int limit, CancellationToken ct)
        => ReadAsync(FinancePermissions.TranslationView, c => store.ListTranslationsAsync(ledgerId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<ReportTranslationRunDto> RunTranslationToVndAsync(Guid ledgerId, Guid periodId, string sourceCurrency, string closingRateText, string averageRateText, string historicalRateText, decimal assets, decimal liabilities, decimal equity, decimal netProfit, string policyVersion, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || periodId == Guid.Empty) throw Invalid("ledgerId", "Required.");
        if (!DecimalText.TryParse(closingRateText, 12, 20, out var cr) || !DecimalText.TryParse(averageRateText, 12, 20, out var ar) || !DecimalText.TryParse(historicalRateText, 12, 20, out var hr)) throw Invalid("rate", "Invalid.");
        var tr = FinanceExtendedMath.TranslateFinancialsToVnd(assets, liabilities, equity, netProfit, cr, ar, hr);
        var payload = JsonSerializer.Serialize(new { assetsVnd = DecimalText.Format(tr.AssetsVnd), liabilitiesVnd = DecimalText.Format(tr.LiabilitiesVnd), equityHistoricalVnd = DecimalText.Format(tr.EquityHistoricalVnd), netProfitVnd = DecimalText.Format(tr.NetProfitVnd), translationEquityDiff = DecimalText.Format(tr.TranslationEquityDiff) });
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.TranslationRun, ct).ConfigureAwait(false);
            var dto = new ReportTranslationRunDto(ids.NewId(), ledgerId, periodId, sourceCurrency.Trim().ToUpperInvariant(), "VND", DecimalText.Format(cr), DecimalText.Format(ar), DecimalText.Format(hr), DecimalText.Format(tr.TranslationEquityDiff), Text(policyVersion, "policyVersion", 64), payload, "calculated", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertTranslationAsync(dto, cr, ar, hr, tr.TranslationEquityDiff, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.translation.calculated", "fin.translation", dto.Id, "FIN-20", $"Diff {DecimalText.Format(tr.TranslationEquityDiff)}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.translation", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("fin.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "fin.input.invalid", m));
}
