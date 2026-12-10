using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Tax.Application;

[Capability("TAX-04")]
public sealed class TaxEinvoiceCorrectionService(ITransactionRunner transactions, ITaxComplianceStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<EinvoiceCorrectionDto>> ListAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(TaxPermissions.EinvoiceView, c).ConfigureAwait(false); return await store.ListCorrectionsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<EinvoiceCorrectionDto> CreateAsync(Guid originalDocId, string method, string reason, string deltaText, CancellationToken cancellationToken)
    {
        var r = string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500 ? throw Invalid("reason", "1..500.") : reason.Trim();
        if (!DecimalText.TryParse(deltaText, 8, 20, out var delta)) throw Invalid("deltaAmount", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(method == "replace" ? TaxPermissions.EinvoiceReplace : TaxPermissions.EinvoiceAdjust, ct).ConfigureAwait(false);
            var orig = await store.GetEinvoiceAsync(originalDocId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("original e-invoice"));
            TaxExtendedMath.ValidateEinvoiceCorrectionMethod(orig, method);
            var dto = new EinvoiceCorrectionDto(ids.NewId(), originalDocId, method, r, DecimalText.Format(delta), method == "notice_04ss" ? $"04SS-{originalDocId:N}"[..16] : null, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertCorrectionAsync(dto, delta, ct).ConfigureAwait(false);
            if (method is "adjust" or "replace" && orig.LockedCorrectionMethod is null)
                await store.UpdateEinvoiceAsync(orig with { LockedCorrectionMethod = method }, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("tax.einvoice.correction_created", "tax.einvoice", originalDocId, "TAX-04", $"{method}: {r}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "tax.einvoice_correction", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<EinvoiceCorrectionDto> ApproveAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.EinvoiceNotifyError, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetCorrectionAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("e-invoice correction"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            var orig = await store.GetEinvoiceAsync(cur.OriginalDocumentId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("original e-invoice"));
            if (cur.ProposedBy == actor || orig.IssuedBy == actor)
                throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver distinct from proposer and original issuer required (SOD-11)."));
            await store.ApproveCorrectionAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetCorrectionAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "approved", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("tax.einvoice.correction_approved", "tax.einvoice_correction", id, "TAX-04", cur.CorrectionMethod), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "tax.einvoice_correction", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("tax.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "tax.input.invalid", m));
}
