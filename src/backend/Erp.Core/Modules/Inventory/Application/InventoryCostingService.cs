using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Inventory.Application;

[Capability("INV-06")]
public sealed class InventoryCostingService(ITransactionRunner tx, IInventoryStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<CostBookPolicyDto>> ListPoliciesAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { InvUtil.RequireCompany(scopes); await perms.RequireAsync(InventoryPermissions.CostingView, c).ConfigureAwait(false); return await store.ListCostPoliciesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<CostBookPolicyDto> CreatePolicyAsync(string code, string itemGroup, string method, bool allowNeg, DateOnly effFrom, CancellationToken cancellationToken)
    {
        if (method is not ("moving_average" or "fifo" or "period_weighted_average" or "specific_identification")) throw InvUtil.Bad("costingMethod", "Invalid.");
        return tx.ExecuteAsync(async ct =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(InventoryPermissions.CostingConfigure, ct).ConfigureAwait(false);
            var dto = new CostBookPolicyDto(ids.NewId(), InvUtil.Txt(code, "code", 32).ToUpperInvariant(), InvUtil.Txt(itemGroup, "itemGroup", 64), method, allowNeg, effFrom, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertCostPolicyAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("inv.cost_policy.created", "inv.cost_policy", dto.Id, "INV-06", dto.Code), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "inv.cost_policy", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<CostBookPolicyDto> ApprovePolicyAsync(Guid id, long expectedVer, CancellationToken cancellationToken)
        => tx.ExecuteAsync(async ct =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(InventoryPermissions.CostingConfigure, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetCostPolicyAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("cost policy"));
            if (cur.Version != expectedVer) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw InvUtil.Sod("Independent approver required.");
            await store.ActivateCostPolicyAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetCostPolicyAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "active", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("inv.cost_policy.approved", "inv.cost_policy", id, "INV-06", cur.Code), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(200, "inv.cost_policy", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<CostRunDto>> ListRunsAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { InvUtil.RequireCompany(scopes); await perms.RequireAsync(InventoryPermissions.CostingView, c).ConfigureAwait(false); return await store.ListCostRunsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<CostRunDto> RunCostingAsync(string periodKey, string method, string runKind, string recT, string postT, CancellationToken cancellationToken)
    {
        if (runKind is not ("periodic" or "recost_forward" or "close")) throw InvUtil.Bad("runKind", "Invalid.");
        if (!DecimalText.TryParse(recT, 8, 20, out var rec) || !DecimalText.TryParse(postT, 8, 20, out var post)) throw InvUtil.Bad("recomputedCost", "Invalid.");
        var pk = InvUtil.Txt(periodKey, "periodKey", 16);
        var delta = InventoryCostingMath.ComputeRecostDelta(rec, post, 0);
        return tx.ExecuteAsync(async ct =>
        {
            InvUtil.RequireCompany(scopes);
            await perms.RequireAsync(runKind == "close" ? InventoryPermissions.CostingClose : InventoryPermissions.CostingRun, ct).ConfigureAwait(false);
            if (await store.FindCostRunAsync(pk, runKind, ct).ConfigureAwait(false) is { } ex) return ex;
            var dto = new CostRunDto(ids.NewId(), pk, InvUtil.Txt(method, "costingMethod", 32), runKind, DecimalText.Format(delta), runKind == "close" ? "closed" : "completed", null, 1);
            await store.InsertCostRunAsync(dto, delta, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("inv.costing.run", "inv.cost_run", dto.Id, "INV-06", $"{pk}/{runKind}"), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "inv.cost_run", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }
}
