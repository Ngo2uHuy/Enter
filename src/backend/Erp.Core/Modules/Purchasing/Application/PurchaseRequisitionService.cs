using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Purchasing.Application;

[Capability("PUR-01")]
public sealed class PurchaseRequisitionService(ITransactionRunner tx, IPurchasingStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<PurchaseRequisitionDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { PurUtil.RequireCompany(scopes); await perms.RequireAsync(PurchasingPermissions.ReqView, c).ConfigureAwait(false); return await store.ListRequisitionsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<PurchaseRequisitionDto> CreateAsync(string no, string cc, Guid itemId, string qtyT, string estT, string cur, string reason, CancellationToken ct0)
    {
        if (itemId == Guid.Empty) throw PurUtil.Bad("itemId", "Required.");
        if (!DecimalText.TryParse(qtyT, 8, 20, out var qty) || qty <= 0m || !DecimalText.TryParse(estT, 8, 20, out var est) || est < 0m) throw PurUtil.Bad("quantity", "Invalid.");
        return tx.ExecuteAsync(async ct =>
        {
            PurUtil.RequireCompany(scopes);
            await perms.RequireAsync(PurchasingPermissions.ReqCreate, ct).ConfigureAwait(false);
            var dto = new PurchaseRequisitionDto(ids.NewId(), PurUtil.Txt(no, "requisitionNo", 64).ToUpperInvariant(), PurUtil.Txt(cc, "costCenterCode", 32).ToUpperInvariant(), itemId, DecimalText.Format(qty), DecimalText.Format(est), PurUtil.Txt(cur, "currencyCode", 3).ToUpperInvariant(), PurUtil.Txt(reason, "reason", 300), "submitted", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertRequisitionAsync(dto, qty, est, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("pur.requisition.created", "pur.requisition", dto.Id, "PUR-01", dto.RequisitionNo), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "pur.requisition", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<PurchaseRequisitionDto> ApproveAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        PurUtil.RequireCompany(scopes);
        await perms.RequireAsync(PurchasingPermissions.ReqApprove, ct).ConfigureAwait(false);
        var actor = scopes.Current.RequiredUser.Value;
        var cur = await store.GetRequisitionAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("requisition"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.CreatedBy == actor) throw PurUtil.Sod("Requester cannot self-approve requisition (PUR-01).");
        var next = cur with { Status = "approved", ApprovedBy = actor };
        await store.UpdateRequisitionAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetRequisitionAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("pur.requisition.approved", "pur.requisition", id, "PUR-01", cur.RequisitionNo), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "pur.requisition", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);
}
