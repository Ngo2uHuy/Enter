using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Reference;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.MasterData.Application;

[Capability("MDM-04")]
public sealed class FxRateAdministration(ITransactionRunner transactions, IRatesTermsCoaStore store,
    ICurrencyCatalog currencies, IPermissionService permissions, IExecutionScopeAccessor scopes,
    IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<ExchangeRateDto>> ListRatesAsync(string? rateType, DateOnly? asOf, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return transactions.ReadAsync(async c =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(MasterDataPermissions.FxRateView, c).ConfigureAwait(false);
            return await store.ListRatesAsync(rateType, asOf, limit, c).ConfigureAwait(false);
        }, ct);
    }

    public Task<ExchangeRateDto> CreateRateAsync(CreateExchangeRateCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.RateType is not ("spot" or "buy" or "sell" or "closing" or "customs")) throw Invalid("rateType", "Invalid rateType.");
        if (cmd.QuoteBasis is not ("direct" or "indirect")) throw Invalid("quoteBasis", "direct|indirect.");
        var from = cmd.FromCurrency.Trim().ToUpperInvariant();
        var to = cmd.ToCurrency.Trim().ToUpperInvariant();
        if (from == to) throw Invalid("toCurrency", "From and To currency must differ.");
        if (!DecimalText.TryParse(cmd.Rate, 12, 24, out var rate) || rate <= 0m) throw Invalid("rate", "Positive decimal rate.");
        if (string.IsNullOrWhiteSpace(cmd.SourceName) || cmd.SourceName.Trim().Length > 100) throw Invalid("sourceName", "Max 100.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(MasterDataPermissions.FxRateEdit, ct).ConfigureAwait(false);
            if (await currencies.FindAsync(from, ct).ConfigureAwait(false) is null || await currencies.FindAsync(to, ct).ConfigureAwait(false) is null)
                throw Invalid("fromCurrency", "Invalid currency.");
            var item = new ExchangeRateDto(ids.NewId(), cmd.RateType, from, to, cmd.QuoteBasis, DecimalText.Format(rate), cmd.EffectiveDate, cmd.SourceName.Trim(), "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertRateAsync(item, rate, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mdm.fx_rate.created", "mdm.fx_rate", item.Id, "MDM-04", "Create FX rate", After: JsonSerializer.SerializeToElement(item)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mdm.fx_rate", item.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return item;
        }, cancellationToken);
    }

    public Task<ExchangeRateDto> ApproveRateAsync(Guid id, long version, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(MasterDataPermissions.FxRateApprove, ct).ConfigureAwait(false);
            var cur = await store.GetRateAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("exchange rate"));
            if (cur.Version != version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "draft") throw new ErpException(new ErpError("mdm.fx_rate.immutable", ErrorKind.Conflict, "Approved rate is immutable."));
            var actor = scopes.Current.RequiredUser.Value;
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("mdm.fx_rate.independent_required", ErrorKind.Forbidden, "Independent approver required."));
            await store.ApproveRateAsync(cur, actor, ct).ConfigureAwait(false);
            var updated = await store.GetRateAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "approved", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("mdm.fx_rate.approved", "mdm.fx_rate", updated.Id, "MDM-04", "Approve FX rate", After: JsonSerializer.SerializeToElement(updated)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "mdm.fx_rate", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, cancellationToken);

    private void RequireCompanyScope() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("mdm.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "mdm.input.invalid", m));
}
