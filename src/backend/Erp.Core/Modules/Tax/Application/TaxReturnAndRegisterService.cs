using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Tax.Application;

[Capability("TAX-02")]
[Capability("TAX-05")]
[Capability("TAX-06")]
[Capability("TAX-09")]
public sealed class TaxReturnAndRegisterService(ITransactionRunner transactions, ITaxComplianceStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<VatFactDto>> ListVatFactsAsync(string? periodKey, int limit, CancellationToken ct)
        => ReadAsync(TaxPermissions.RegisterView, c => store.ListVatFactsAsync(periodKey, Math.Clamp(limit, 1, 100), c), ct);
    public Task<IReadOnlyList<TaxReturnDto>> ListReturnsAsync(int limit, CancellationToken ct)
        => ReadAsync(TaxPermissions.ReturnView, c => store.ListReturnsAsync(Math.Clamp(limit, 1, 100), c), ct);
    public Task<IReadOnlyList<WithholdingFactDto>> ListWithholdingsAsync(int limit, CancellationToken ct)
        => ReadAsync(TaxPermissions.WithholdingView, c => store.ListWithholdingsAsync(Math.Clamp(limit, 1, 100), c), ct);
    public Task<IReadOnlyList<CitWorkingPaperDto>> ListCitAsync(int limit, CancellationToken ct)
        => ReadAsync(TaxPermissions.CitView, c => store.ListCitAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<VatFactDto> RecordVatFactAsync(string direction, string sourceType, Guid sourceId, string taxCode, DateOnly taxDate, string periodKey, string netText, string taxText, bool recoverable, string currency, CancellationToken cancellationToken)
    {
        if (direction is not ("input" or "output") || sourceId == Guid.Empty) throw Invalid("direction", "input|output.");
        if (!DecimalText.TryParse(netText, 8, 20, out var net) || !DecimalText.TryParse(taxText, 8, 20, out var tax)) throw Invalid("netAmount", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.RegisterReconcile, ct).ConfigureAwait(false);
            var dto = new VatFactDto(ids.NewId(), direction, Text(sourceType, "sourceType", 64), sourceId, Text(taxCode, "taxCode", 32).ToUpperInvariant(), taxDate, Text(periodKey, "taxPeriodKey", 32), DecimalText.Format(net), DecimalText.Format(tax), recoverable, Text(currency, "currencyCode", 3).ToUpperInvariant());
            await store.InsertVatFactAsync(dto, net, tax, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("tax.vat_fact.recorded", "tax.vat_fact", dto.Id, "TAX-02", $"{direction}/{dto.TaxCode}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "tax.vat_fact", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<TaxReturnDto> PrepareReturnAsync(string kind, string periodKey, string schemaVersion, string payableText, string payloadJson, CancellationToken cancellationToken)
    {
        if (kind is not ("vat" or "cit_provisional" or "cit_final" or "pit_monthly" or "pit_final" or "fct")) throw Invalid("returnKind", "Invalid.");
        if (!DecimalText.TryParse(payableText, 8, 20, out var pay)) throw Invalid("payableAmount", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.ReturnPrepare, ct).ConfigureAwait(false);
            var dto = new TaxReturnDto(ids.NewId(), kind, Text(periodKey, "taxPeriodKey", 32), Text(schemaVersion, "schemaVersion", 32), DecimalText.Format(pay), string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson, "draft", null, null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertReturnAsync(dto, pay, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("tax.return.prepared", "tax.return", dto.Id, "TAX-05", $"{kind}/{periodKey}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "tax.return", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<TaxReturnDto> ApproveReturnAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.ReturnApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("tax return"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "draft") throw new ErpException(new ErpError("tax.return.not_draft", ErrorKind.Conflict, "Only draft return can be approved."));
            if (cur.PreparedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdateReturnAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("tax.return.approved", "tax.return", id, "TAX-05", "Approved"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "tax.return", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    /// <summary>TAX-05: xuất XML chuyển trạng thái sang exported, KHÔNG tự đánh dấu đã nộp (filed).</summary>
    public Task<TaxReturnDto> ExportReturnAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.ReturnExport, ct).ConfigureAwait(false);
            var cur = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("tax return"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status is not ("approved" or "exported")) throw new ErpException(new ErpError("tax.return.not_approved", ErrorKind.Conflict, "Return must be approved before export."));
            var next = cur with { Status = "exported" };
            await store.UpdateReturnAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("tax.return.exported", "tax.return", id, "TAX-05", cur.SchemaVersion), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "tax.return", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<TaxReturnDto> MarkReturnFiledAsync(Guid id, long expectedVersion, string confirmationNo, CancellationToken cancellationToken)
    {
        var conf = Text(confirmationNo, "filingConfirmationNo", 128);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.ReturnMarkFiled, ct).ConfigureAwait(false);
            var cur = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("tax return"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status == "filed") throw new ErpException(new ErpError("tax.return.already_filed", ErrorKind.Conflict, "Filed return is locked (TAX-05)."));
            if (cur.Status == "draft") throw new ErpException(new ErpError("tax.return.not_approved", ErrorKind.Conflict, "Return must be approved/exported before marking filed."));
            var next = cur with { Status = "filed", FilingConfirmationNo = conf, FiledAt = clock.UtcNow };
            await store.UpdateReturnAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetReturnAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("tax.return.filed", "tax.return", id, "TAX-05", conf), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "tax.return", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    public Task<WithholdingFactDto> CalculateWithholdingAsync(string kind, string partyRef, DateOnly taxDate, string grossText, string rateText, string currency, string ruleVersion, CancellationToken cancellationToken)
    {
        if (kind is not ("wht" or "reverse_charge" or "import_tax" or "pit_irregular")) throw Invalid("kind", "Invalid.");
        if (!DecimalText.TryParse(grossText, 8, 20, out var gross) || gross <= 0m || !DecimalText.TryParse(rateText, 6, 10, out var rate) || rate is < 0m or > 1m) throw Invalid("grossAmount", "Invalid.");
        var withheld = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(gross, rate, "grossAmount"), 0);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.WithholdingCalculate, ct).ConfigureAwait(false);
            var dto = new WithholdingFactDto(ids.NewId(), kind, Text(partyRef, "partyRef", 128), taxDate, DecimalText.Format(gross), DecimalText.Format(rate), DecimalText.Format(withheld), Text(currency, "currencyCode", 3).ToUpperInvariant(), Text(ruleVersion, "ruleVersion", 64), "calculated", 1);
            await store.InsertWithholdingAsync(dto, gross, rate, withheld, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("tax.withholding.calculated", "tax.withholding", dto.Id, "TAX-06", $"{kind}/{ruleVersion}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "tax.withholding", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<CitWorkingPaperDto> PrepareCitAsync(int fiscalYear, string periodKind, string profitText, string nondedText, string? reasonCode, string rateText, CancellationToken cancellationToken)
    {
        if (fiscalYear is < 2000 or > 2100 || periodKind is not ("quarterly_provisional" or "annual_final")) throw Invalid("periodKind", "Invalid.");
        if (!DecimalText.TryParse(profitText, 8, 20, out var profit) || !DecimalText.TryParse(nondedText, 8, 20, out var nonded) || nonded < 0m || !DecimalText.TryParse(rateText, 6, 10, out var rate) || rate is < 0m or > 1m) throw Invalid("accountingProfit", "Invalid.");
        if (nonded > 0m && string.IsNullOrWhiteSpace(reasonCode)) throw Invalid("nondeductibleReasonCode", "Reason code required for non-deductible expenses (TAX-09).");
        var taxable = Math.Max(0m, profit + nonded);
        var citExp = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(taxable, rate, "taxableIncome"), 0);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.CitPrepare, ct).ConfigureAwait(false);
            var dto = new CitWorkingPaperDto(ids.NewId(), fiscalYear, periodKind, DecimalText.Format(profit), DecimalText.Format(nonded), reasonCode?.Trim(), DecimalText.Format(taxable), DecimalText.Format(rate), DecimalText.Format(citExp), "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertCitAsync(dto, profit, nonded, taxable, rate, citExp, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("tax.cit.prepared", "tax.cit", dto.Id, "TAX-09", $"{fiscalYear}/{periodKind}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "tax.cit", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<CitWorkingPaperDto> ApproveCitAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.CitApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetCitAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("CIT working paper"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.PreparedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            await store.ApproveCitAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetCitAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "approved", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("tax.cit.approved", "tax.cit", id, "TAX-09", "Approved"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "tax.cit", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("tax.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "tax.input.invalid", m));
}
