using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Tax.Application;

[Capability("TAX-03")]
[Capability("TAX-12")]
public sealed class TaxEinvoiceIssueService(ITransactionRunner transactions, ITaxComplianceStore store, IPermissionService permissions,
    IStepUpVerifier stepUp, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<EinvoiceDocumentDto>> ListAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(TaxPermissions.EinvoiceView, c).ConfigureAwait(false); return await store.ListEinvoicesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<EinvoiceDocumentDto> IssueAsync(Guid seriesId, Guid srcInvId, string reqRef, string payMethod, bool isRegAsset, string totText, string vatText, Guid sessionId, CancellationToken cancellationToken)
    {
        if (seriesId == Guid.Empty || srcInvId == Guid.Empty || string.IsNullOrWhiteSpace(reqRef)) throw new ErpException(PlatformErrors.InvalidField("seriesId", "tax.input.invalid", "Required."));
        var r = reqRef.Trim();
        if (!DecimalText.TryParse(totText, 8, 20, out var tot) || tot < 0m || !DecimalText.TryParse(vatText, 8, 20, out var vat) || vat < 0m) throw new ErpException(PlatformErrors.InvalidField("totalAmount", "tax.input.invalid", "Invalid."));
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.EinvoiceIssue, ct).ConfigureAwait(false);
            if (await store.FindEinvoiceByRequestRefAsync(r, ct).ConfigureAwait(false) is { } existing) return existing;
            var ser = await store.GetSeriesAsync(seriesId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("e-invoice series"));
            if (ser.Status != "active") throw new ErpException(new ErpError("tax.einvoice.series_inactive", ErrorKind.Conflict, "Series must be active."));
            if (!ser.IsPosCashRegister) await stepUp.RequireStepUpAsync(sessionId, "tax.einvoice_lifecycle.sign", ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var dto = new EinvoiceDocumentDto(ids.NewId(), seriesId, srcInvId, r, null, null, string.IsNullOrWhiteSpace(payMethod) ? "TM/CK" : payMethod.Trim(), ser.IsPosCashRegister, isRegAsset, ser.XmlSchemaVersion, DecimalText.Format(tot), DecimalText.Format(vat), "pending", null, ser.IsPosCashRegister ? null : actor, actor, 1);
            await store.InsertEinvoiceAsync(dto, tot, vat, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("tax.einvoice.queued", "tax.einvoice", dto.Id, "TAX-03", r), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "tax.einvoice", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    /// <summary>TAX-03/12 (Q18): đối soát kết quả từ nhà cung cấp HĐĐT mà không phát hành lại số mới khi trạng thái pending/unknown.</summary>
    public Task<EinvoiceDocumentDto> ReconcileProviderStatusAsync(Guid id, long expectedVersion, string providerStatus, string? providerInvoiceNo, string? taxAuthorityCode, CancellationToken cancellationToken)
    {
        if (providerStatus is not ("issued" or "unknown" or "failed")) throw new ErpException(PlatformErrors.InvalidField("status", "tax.input.invalid", "issued|unknown|failed."));
        if (providerStatus == "issued" && string.IsNullOrWhiteSpace(providerInvoiceNo))
            throw new ErpException(PlatformErrors.InvalidField("providerInvoiceNo", "tax.einvoice.number_required", "Authoritative provider invoice number required (Q18)."));
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.EinvoiceRetry, ct).ConfigureAwait(false);
            var cur = await store.GetEinvoiceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("e-invoice"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status == "issued") return cur;
            var next = cur with { Status = providerStatus, ProviderInvoiceNo = providerInvoiceNo?.Trim() ?? cur.ProviderInvoiceNo, TaxAuthorityCode = taxAuthorityCode?.Trim() ?? cur.TaxAuthorityCode };
            await store.UpdateEinvoiceAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetEinvoiceAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("tax.einvoice.reconciled", "tax.einvoice", id, "TAX-03", $"{providerStatus} {saved.ProviderInvoiceNo}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "tax.einvoice", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("tax.company_scope")); _ = scopes.Current.RequiredTenant; }
}
