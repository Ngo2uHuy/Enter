using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Numbering;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Tax.Application;

[Capability("TAX-10")]
[Capability("TAX-11")]
public sealed class TaxFctAndPitService(ITransactionRunner transactions, ITaxComplianceStore store, INumberingService numbering,
    IPermissionService permissions, IFieldMaskingService masking, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<FctRecordDto>> ListFctAsync(int limit, CancellationToken ct)
        => ReadAsync(TaxPermissions.ContractorView, c => store.ListFctAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<FctRecordDto> CalculateFctAsync(string contractor, string mode, string amountText, string vatRateText, string citRateText, string currency, CancellationToken cancellationToken)
    {
        if (mode is not ("gross" or "net")) throw Invalid("contractMode", "gross|net.");
        if (!DecimalText.TryParse(amountText, 8, 20, out var amt) || !DecimalText.TryParse(vatRateText, 6, 10, out var vr) || !DecimalText.TryParse(citRateText, 6, 10, out var cr)) throw Invalid("contractAmount", "Invalid.");
        var (fctCit, fctVat) = TaxExtendedMath.ComputeFct(amt, cr, vr, mode, 0);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.ContractorCalculate, ct).ConfigureAwait(false);
            var dto = new FctRecordDto(ids.NewId(), Text(contractor, "contractorName", 200), mode, DecimalText.Format(amt), DecimalText.Format(vr), DecimalText.Format(cr), DecimalText.Format(fctVat), DecimalText.Format(fctCit), currency.Trim().ToUpperInvariant(), "calculated", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertFctAsync(dto, amt, vr, cr, fctVat, fctCit, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("tax.fct.calculated", "tax.fct", dto.Id, "TAX-10", mode), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "tax.fct", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<FctRecordDto> ApproveFctAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.ContractorApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetFctAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("FCT record"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            await store.ApproveFctAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetFctAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "approved", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("tax.fct.approved", "tax.fct", id, "TAX-10", "Approved"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "tax.fct", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<PitCertificateDto>> ListPitCertificatesAsync(int limit, CancellationToken ct)
        => ReadAsync(TaxPermissions.PitCertView, async c =>
        {
            var items = await store.ListPitCertificatesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false);
            var canUnmask = await permissions.HasAsync(TaxPermissions.PitCertSensitiveView, c).ConfigureAwait(false);
            return canUnmask ? items : items.Select(p => p with { RecipientTaxId = masking.Mask(p.RecipientTaxId, "last4") ?? "" }).ToList();
        }, ct);

    public Task<PitCertificateDto> IssuePitCertificateAsync(string recipientName, string recipientTaxId, string periodKey, string taxableText, string withheldText, string policyVer, CancellationToken cancellationToken)
    {
        if (!DecimalText.TryParse(taxableText, 8, 20, out var inc) || inc < 0m || !DecimalText.TryParse(withheldText, 8, 20, out var pit) || pit < 0m) throw Invalid("taxableIncome", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.PitCertIssue, ct).ConfigureAwait(false);
            var no = await numbering.NextAsync(new NumberingRequest("TAX.PIT_CERT", "CTTNCN", periodKey.Trim()), ct).ConfigureAwait(false);
            var dto = new PitCertificateDto(ids.NewId(), no.Formatted, Text(recipientName, "recipientName", 200), Text(recipientTaxId, "recipientTaxId", 32), Text(periodKey, "taxPeriodKey", 16), DecimalText.Format(inc), DecimalText.Format(pit), Text(policyVer, "policyVersion", 64), "issued", 1);
            await store.InsertPitCertificateAsync(dto, inc, pit, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("tax.pit_cert.issued", "tax.pit_cert", dto.Id, "TAX-11", no.Formatted), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "tax.pit_cert", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto with { RecipientTaxId = masking.Mask(dto.RecipientTaxId, "last4") ?? "" };
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("tax.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "tax.input.invalid", m));
}
