using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Sales.Application;

[Capability("SAL-03")]
public sealed class SalesPriceListService(ITransactionRunner tx, ISalesStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<PriceListDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { SalUtil.RequireCompany(scopes); await perms.RequireAsync(SalesPermissions.PriceListView, c).ConfigureAwait(false); return await store.ListPriceListsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<PriceListDto> CreateAsync(string code, string name, Guid itemId, string priceT, string maxDiscT, string cur, DateOnly from, DateOnly? to, CancellationToken ct0)
    {
        if (itemId == Guid.Empty || (to is not null && to < from)) throw SalUtil.Bad("effectiveFrom", "Invalid.");
        if (!DecimalText.TryParse(priceT, 8, 20, out var pr) || pr < 0m || !DecimalText.TryParse(maxDiscT, 6, 10, out var md) || md is < 0m or > 1m) throw SalUtil.Bad("unitPrice", "Invalid.");
        return tx.ExecuteAsync(async ct =>
        {
            SalUtil.RequireCompany(scopes);
            await perms.RequireAsync(SalesPermissions.PriceListConfigure, ct).ConfigureAwait(false);
            var dto = new PriceListDto(ids.NewId(), SalUtil.Txt(code, "code", 32).ToUpperInvariant(), SalUtil.Txt(name, "name", 200), itemId, DecimalText.Format(pr), DecimalText.Format(md), SalUtil.Txt(cur, "currencyCode", 3).ToUpperInvariant(), from, to, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertPriceListAsync(dto, pr, md, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("sal.price_list.created", "sal.price_list", dto.Id, "SAL-03", dto.Code), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "sal.price_list", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<PriceListDto> ApproveAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        SalUtil.RequireCompany(scopes);
        await perms.RequireAsync(SalesPermissions.PriceListApprove, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetPriceListAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("price list"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.CreatedBy == actor) throw SalUtil.Sod("Independent approver required for price list (SAL-03).");
        await store.ActivatePriceListAsync(cur, actor, ct).ConfigureAwait(false);
        var saved = await store.GetPriceListAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "active", ApprovedBy = actor, Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("sal.price_list.approved", "sal.price_list", id, "SAL-03", cur.Code), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "sal.price_list", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);
}
