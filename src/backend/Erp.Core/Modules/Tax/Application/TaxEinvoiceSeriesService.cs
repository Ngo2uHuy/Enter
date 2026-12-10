using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Tax.Application;

[Capability("TAX-12")]
public sealed class TaxEinvoiceSeriesService(ITransactionRunner transactions, ITaxComplianceStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<EinvoiceSeriesDto>> ListSeriesAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(TaxPermissions.EinvoiceLifecycleView, c).ConfigureAwait(false); return await store.ListSeriesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<EinvoiceSeriesDto> CreateSeriesAsync(string provider, string formCode, string seriesCode, bool hasTaxCode, bool isPos, string xmlVersion, DateOnly effFrom, CancellationToken cancellationToken)
    {
        var p = Text(provider, "providerCode", 64).ToUpperInvariant(); var f = Text(formCode, "formCode", 32); var s = Text(seriesCode, "seriesCode", 32).ToUpperInvariant();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.EinvoiceLifecycleSeriesConfigure, ct).ConfigureAwait(false);
            var dto = new EinvoiceSeriesDto(ids.NewId(), p, f, s, hasTaxCode, isPos, string.IsNullOrWhiteSpace(xmlVersion) ? "QD1233" : xmlVersion.Trim(), "provider", effFrom, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertSeriesAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("tax.einvoice_series.created", "tax.einvoice_series", dto.Id, "TAX-12", $"{f}/{s}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "tax.einvoice_series", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<EinvoiceSeriesDto> ApproveSeriesAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.EinvoiceLifecycleRegister, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetSeriesAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("e-invoice series"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            await store.ActivateSeriesAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetSeriesAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "active", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("tax.einvoice_series.approved", "tax.einvoice_series", id, "TAX-12", "Approved"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "tax.einvoice_series", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("tax.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw new ErpException(PlatformErrors.InvalidField(f, "tax.input.invalid", $"1..{max}.")) : v.Trim();
}
