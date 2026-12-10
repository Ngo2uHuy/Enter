using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Sales.Application;

[Capability("SAL-01")]
public sealed class SalesQuoteService(ITransactionRunner tx, ISalesStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<SalesQuoteDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { SalUtil.RequireCompany(scopes); await perms.RequireAsync(SalesPermissions.QuoteView, c).ConfigureAwait(false); return await store.ListQuotesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<SalesQuoteDto> CreateAsync(string no, Guid custId, Guid itemId, string qtyT, string prT, string discT, string maxDiscT, string taxT, string cur, DateOnly validUntil, CancellationToken ct0)
    {
        if (custId == Guid.Empty || itemId == Guid.Empty) throw SalUtil.Bad("customerPartyId", "Required.");
        if (!DecimalText.TryParse(qtyT, 8, 20, out var qty) || !DecimalText.TryParse(prT, 8, 20, out var pr) || !DecimalText.TryParse(discT, 6, 10, out var disc) || !DecimalText.TryParse(maxDiscT, 6, 10, out var md) || !DecimalText.TryParse(taxT, 6, 10, out var tax)) throw SalUtil.Bad("quantity", "Invalid.");
        var (_, _, tot) = SalesMath.ComputeLineTotals(qty, pr, disc, md, tax, 0);
        return tx.ExecuteAsync(async ct =>
        {
            SalUtil.RequireCompany(scopes);
            await perms.RequireAsync(SalesPermissions.QuoteCreate, ct).ConfigureAwait(false);
            var dto = new SalesQuoteDto(ids.NewId(), SalUtil.Txt(no, "quoteNo", 64).ToUpperInvariant(), custId, itemId, DecimalText.Format(qty), DecimalText.Format(pr), DecimalText.Format(disc), DecimalText.Format(tax), DecimalText.Format(tot), SalUtil.Txt(cur, "currencyCode", 3).ToUpperInvariant(), validUntil, 1, "submitted", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertQuoteAsync(dto, qty, pr, disc, tax, tot, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("sal.quote.created", "sal.quote", dto.Id, "SAL-01", dto.QuoteNo), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "sal.quote", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<SalesQuoteDto> ApproveAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        SalUtil.RequireCompany(scopes);
        await perms.RequireAsync(SalesPermissions.QuoteApprove, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetQuoteAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales quote"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.ValidUntil < DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            throw new ErpException(new ErpError("sal.quote.expired", ErrorKind.Conflict, "Expired quote must be reconfirmed (SAL-01)."));
        if (cur.CreatedBy == actor) throw SalUtil.Sod("Creator cannot approve own quote (SAL-01).");
        var next = cur with { Status = "approved", ApprovedBy = actor };
        await store.UpdateQuoteAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetQuoteAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("sal.quote.approved", "sal.quote", id, "SAL-01", cur.QuoteNo), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "sal.quote", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);
}
