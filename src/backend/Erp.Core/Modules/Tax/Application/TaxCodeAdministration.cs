using System.Text.Json;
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

public sealed record CreateTaxCodeCommand(string CountryCode, string Code, string Name, string TaxKind, string Rate,
    string PriceMode, string RoundingMode, bool Recoverable, string AccountRole, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string LegalBasis);

public interface ITaxCodeStore
{
    Task<IReadOnlyList<TaxCodeDto>> ListAsync(DateOnly? effectiveOn, int limit, CancellationToken ct);
    Task<TaxCodeDto?> GetAsync(Guid id, CancellationToken ct);
    Task<TaxCodeDto?> FindEffectiveAsync(string code, DateOnly onDate, CancellationToken ct);
    Task InsertAsync(TaxCodeDto taxCode, decimal rate, CancellationToken ct);
    Task ApproveAsync(TaxCodeDto taxCode, Guid approvedBy, CancellationToken ct);
}

[Capability("TAX-01")]
public sealed class TaxCodeAdministration(ITransactionRunner transactions, ITaxCodeStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<TaxCodeDto>> ListAsync(DateOnly? effectiveOn, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "1..100.");
        return transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(TaxPermissions.CodeView, c).ConfigureAwait(false); return await store.ListAsync(effectiveOn, limit, c).ConfigureAwait(false); }, ct);
    }

    public Task<TaxCodeDto> ResolveEffectiveAsync(string code, DateOnly onDate, CancellationToken ct)
        => transactions.ReadAsync(async c =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.CodeView, c).ConfigureAwait(false);
            return await store.FindEffectiveAsync(code.Trim().ToUpperInvariant(), onDate, c).ConfigureAwait(false)
                ?? throw new ErpException(new ErpError("LEGAL_BINDING_NOT_APPROVED", ErrorKind.Conflict, $"No approved tax code '{code}' on {onDate:yyyy-MM-dd}."));
        }, ct);

    public Task<TaxCodeDto> CreateAsync(CreateTaxCodeCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var country = Text(cmd.CountryCode, "countryCode", 8).ToUpperInvariant();
        var code = Text(cmd.Code, "code", 32).ToUpperInvariant();
        var name = Text(cmd.Name, "name", 200);
        if (cmd.TaxKind is not ("vat_output" or "vat_input" or "vat_exempt" or "vat_zero" or "cit" or "wht" or "fct" or "pit")) throw Invalid("taxKind", "Invalid.");
        if (!DecimalText.TryParse(cmd.Rate, 6, 10, out var rate) || rate is < 0m or > 1m) throw Invalid("rate", "0..1.");
        if (cmd.PriceMode is not ("exclusive" or "inclusive")) throw Invalid("priceMode", "Invalid.");
        if (cmd.RoundingMode is not ("per_line" or "per_document")) throw Invalid("roundingMode", "Invalid.");
        var role = Text(cmd.AccountRole, "accountRole", 80);
        var basis = Text(cmd.LegalBasis, "legalBasis", 300);
        if (cmd.EffectiveTo is { } to && to < cmd.EffectiveFrom) throw Invalid("effectiveTo", "Invalid range.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.CodeConfigure, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var dto = new TaxCodeDto(ids.NewId(), country, code, name, cmd.TaxKind, DecimalText.Format(rate), cmd.PriceMode, cmd.RoundingMode, cmd.Recoverable, role, cmd.EffectiveFrom, cmd.EffectiveTo, basis, "draft", actor, null, 1);
            await store.InsertAsync(dto, rate, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("tax.code.created", "tax.code", dto.Id, "TAX-01", basis, After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "tax.code", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<TaxCodeDto> ApproveAsync(Guid taxCodeId, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(TaxPermissions.CodeApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetAsync(taxCodeId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("tax code"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "draft") throw new ErpException(new ErpError("tax.code.invalid_state", ErrorKind.Conflict, "Not draft."));
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            await store.ApproveAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetAsync(taxCodeId, ct).ConfigureAwait(false) ?? cur with { Status = "approved", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("tax.code.approved", "tax.code", saved.Id, "TAX-01", "Approve", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "tax.code", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("tax.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "tax.input.invalid", m));
}
