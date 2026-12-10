using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Numbering;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Inventory.Application;

[Capability("INV-13")]
public sealed class InventoryTransferDocService(ITransactionRunner tx, IInventoryStore store, INumberingService numbering,
    IPermissionService perms, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<TransferDocumentDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { InvUtil.RequireCompany(scopes); await perms.RequireAsync(InventoryPermissions.TransferDocView, c).ConfigureAwait(false); return await store.ListTransferDocsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    /// <summary>INV-13: phát hành PXK kiêm VCNB điện tử, số liên tục theo ký hiệu, retry cùng requestRef không cấp số trùng.</summary>
    public Task<TransferDocumentDto> IssueAsync(Guid transferId, string series, string reqRef, string info, CancellationToken ct0)
    {
        if (transferId == Guid.Empty) throw InvUtil.Bad("transferId", "Required.");
        var ser = InvUtil.Txt(series, "seriesCode", 32).ToUpperInvariant();
        var req = InvUtil.Txt(reqRef, "requestRef", 64);
        var tr = InvUtil.Txt(info, "transportInfo", 300);
        return tx.ExecuteAsync(async ct =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(InventoryPermissions.TransferDocIssue, ct).ConfigureAwait(false);
            if (await store.FindTransferDocByRefAsync(req, ct).ConfigureAwait(false) is { } ex) return ex;
            _ = await store.GetTransferAsync(transferId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("stock transfer"));
            var no = await numbering.NextAsync(new NumberingRequest("INV.PXKVCNB", ser, "2026"), ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var dto = new TransferDocumentDto(ids.NewId(), transferId, ser, no.Formatted, req, tr, "issued", actor, actor, 1);
            await store.InsertTransferDocAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("inv.transfer_doc.issued", "inv.transfer_doc", dto.Id, "INV-13", no.Formatted), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "inv.transfer_doc", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }
}
