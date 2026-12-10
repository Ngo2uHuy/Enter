using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Assets.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Assets.Application;

[Capability("AST-04")]
[Capability("AST-06")]
public sealed class AssetDepreciationAndDisposalService(ITransactionRunner transactions, IAssetStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<DepreciationRunDto>> ListDepRunsAsync(Guid? assetId, int limit, CancellationToken ct)
        => ReadAsync(AssetPermissions.DepView, c => store.ListDepRunsAsync(assetId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<DepreciationRunDto> RunDepreciationAsync(Guid assetId, Guid periodId, string periodKey, CancellationToken cancellationToken)
    {
        var pk = string.IsNullOrWhiteSpace(periodKey) ? throw Invalid("periodKey", "Required.") : periodKey.Trim();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AssetPermissions.DepPost, ct).ConfigureAwait(false);
            if (await store.FindDepRunAsync(assetId, pk, ct).ConfigureAwait(false) is { } existing) return existing;
            var asset = await store.GetAssetAsync(assetId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fixed asset"));
            if (asset.Status != "capitalized") throw new ErpException(new ErpError("ast.dep.not_depreciable", ErrorKind.Conflict, "Only capitalized assets depreciate."));
            var pol = await store.GetPolicyAsync(asset.PolicyId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("depreciation policy"));
            var cost = DecimalText.TryParse(asset.OriginalCost, 8, 20, out var c) ? c : 0m;
            var res = DecimalText.TryParse(asset.ResidualValue, 8, 20, out var r) ? r : 0m;
            var acc = DecimalText.TryParse(asset.AccumulatedDepreciation, 8, 20, out var a) ? a : 0m;
            var dep = AssetMath.ComputePeriodDepreciation(cost, res, acc, asset.UsefulLifeMonths, pol.Method, 0);
            var run = new DepreciationRunDto(ids.NewId(), assetId, periodId, pk, DecimalText.Format(dep), "posted", null, 1);
            await store.InsertDepRunAsync(run, dep, ct).ConfigureAwait(false);
            var nextAcc = acc + dep;
            await store.UpdateAssetAsync(asset with { Status = nextAcc >= cost - res ? "fully_depreciated" : asset.Status }, nextAcc, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ast.depreciation.posted", "ast.asset", assetId, "AST-04", $"{pk}: {DecimalText.Format(dep)}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ast.depreciation", run.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return run;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<AssetDisposalDto>> ListDisposalsAsync(int limit, CancellationToken ct)
        => ReadAsync(AssetPermissions.DisposalView, c => store.ListDisposalsAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<AssetDisposalDto> CreateDisposalAsync(Guid assetId, DateOnly date, string kind, string proceedsText, string costText, bool relatedParty, CancellationToken cancellationToken)
    {
        if (kind is not ("sale" or "scrap" or "write_off")) throw Invalid("disposalKind", "Invalid.");
        if (!DecimalText.TryParse(proceedsText, 8, 20, out var proc) || proc < 0m || !DecimalText.TryParse(costText, 8, 20, out var dcost) || dcost < 0m) throw Invalid("proceedsAmount", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AssetPermissions.DisposalCreate, ct).ConfigureAwait(false);
            var asset = await store.GetAssetAsync(assetId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fixed asset"));
            if (asset.Status == "disposed") throw new ErpException(new ErpError("ast.disposal.already_disposed", ErrorKind.Conflict, "Already disposed."));
            var cost = DecimalText.TryParse(asset.OriginalCost, 8, 20, out var c) ? c : 0m;
            var acc = DecimalText.TryParse(asset.AccumulatedDepreciation, 8, 20, out var a) ? a : 0m;
            var (nbv, gl) = AssetMath.ComputeDisposal(cost, acc, proc, dcost);
            var dto = new AssetDisposalDto(ids.NewId(), assetId, date, kind, DecimalText.Format(proc), DecimalText.Format(dcost), DecimalText.Format(nbv), DecimalText.Format(gl), relatedParty, "draft", null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertDisposalAsync(dto, proc, dcost, nbv, gl, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ast.disposal.created", "ast.asset", assetId, "AST-06", kind), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ast.disposal", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<AssetDisposalDto> ApproveAndPostDisposalAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AssetPermissions.DisposalApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetDisposalAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("asset disposal"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status == "posted") return cur;
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required for disposal (AST-06)."));
            var asset = await store.GetAssetAsync(cur.AssetId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fixed asset"));
            var acc = DecimalText.TryParse(asset.AccumulatedDepreciation, 8, 20, out var a) ? a : 0m;
            var next = cur with { Status = "posted", ApprovedBy = actor };
            await store.UpdateDisposalAsync(next, ct).ConfigureAwait(false);
            await store.UpdateAssetAsync(asset with { Status = "disposed" }, acc, ct).ConfigureAwait(false);
            var saved = await store.GetDisposalAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ast.disposal.posted", "ast.asset", cur.AssetId, "AST-06", $"Disposed gain/loss {cur.GainLoss}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ast.disposal", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ast.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ast.input.invalid", m));
}
