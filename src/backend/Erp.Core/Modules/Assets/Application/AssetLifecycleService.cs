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

[Capability("AST-01")]
[Capability("AST-02")]
[Capability("AST-03")]
public sealed class AssetLifecycleService(ITransactionRunner transactions, IAssetStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<DepreciationPolicyDto>> ListPoliciesAsync(int limit, CancellationToken ct)
        => ReadAsync(AssetPermissions.DepPolicyView, c => store.ListPoliciesAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<DepreciationPolicyDto> CreatePolicyAsync(string code, string name, string method, int lifeMonths, string residualRateText, DateOnly effFrom, CancellationToken cancellationToken)
    {
        if (method is not ("straight_line" or "declining_balance" or "units_of_production") || lifeMonths <= 0) throw Invalid("method", "Invalid.");
        if (!DecimalText.TryParse(residualRateText, 6, 10, out var rr) || rr is < 0m or >= 1m) throw Invalid("residualRate", "0..1.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AssetPermissions.DepPolicyConfigure, ct).ConfigureAwait(false);
            var dto = new DepreciationPolicyDto(ids.NewId(), Text(code, "code", 32).ToUpperInvariant(), Text(name, "name", 200), method, lifeMonths, DecimalText.Format(rr), effFrom, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertPolicyAsync(dto, rr, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ast.policy.created", "ast.policy", dto.Id, "AST-03", dto.Code), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ast.policy", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<DepreciationPolicyDto> ApprovePolicyAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AssetPermissions.DepPolicyApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPolicyAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("depreciation policy"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            await store.ActivatePolicyAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetPolicyAsync(id, ct).ConfigureAwait(false) ?? cur with { Status = "active", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ast.policy.approved", "ast.policy", id, "AST-03", cur.Code), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ast.policy", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<FixedAssetDto>> ListAssetsAsync(int limit, CancellationToken ct)
        => ReadAsync(AssetPermissions.AssetView, c => store.ListAssetsAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<FixedAssetDto> CreateAssetAsync(Guid ledgerId, string code, string name, string group, Guid policyId, Guid? srcInvId, Guid? custId, string? loc, DateOnly capDate, string costText, string resText, int life, string cur, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || policyId == Guid.Empty || life <= 0) throw Invalid("policyId", "Required.");
        if (!DecimalText.TryParse(costText, 8, 20, out var cost) || cost <= 0m || !DecimalText.TryParse(resText, 8, 20, out var res) || res < 0m || res >= cost) throw Invalid("originalCost", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AssetPermissions.AssetCreate, ct).ConfigureAwait(false);
            var dto = new FixedAssetDto(ids.NewId(), ledgerId, Text(code, "assetCode", 32).ToUpperInvariant(), Text(name, "name", 200), Text(group, "assetGroup", 64), policyId, srcInvId, custId, loc?.Trim(), capDate, DecimalText.Format(cost), DecimalText.Format(res), "0", life, cur.Trim().ToUpperInvariant(), "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertAssetAsync(dto, cost, res, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ast.asset.created", "ast.asset", dto.Id, "AST-01", dto.AssetCode), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ast.asset", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<FixedAssetDto> CapitalizeAssetAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AssetPermissions.CapitalizationApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetAssetAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fixed asset"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status == "capitalized") return cur;
            if (cur.Status != "draft") throw new ErpException(new ErpError("ast.cap.invalid_state", ErrorKind.Conflict, "Only draft asset can be capitalized."));
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required for capitalization (AST-02)."));
            var acc = DecimalText.TryParse(cur.AccumulatedDepreciation, 8, 20, out var a) ? a : 0m;
            var next = cur with { Status = "capitalized", ApprovedBy = actor };
            await store.UpdateAssetAsync(next, acc, ct).ConfigureAwait(false);
            var saved = await store.GetAssetAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ast.asset.capitalized", "ast.asset", id, "AST-02", cur.AssetCode), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ast.asset", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<FixedAssetDto> AssignCustodianAsync(Guid id, long expectedVersion, Guid? custodianUserId, string? locationName, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AssetPermissions.AssetAssignCustodian, ct).ConfigureAwait(false);
            var cur = await store.GetAssetAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("fixed asset"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            var acc = DecimalText.TryParse(cur.AccumulatedDepreciation, 8, 20, out var a) ? a : 0m;
            var next = cur with { CustodianUserId = custodianUserId, LocationName = locationName?.Trim() };
            await store.UpdateAssetAsync(next, acc, ct).ConfigureAwait(false);
            var saved = await store.GetAssetAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ast.asset.custodian_assigned", "ast.asset", id, "AST-01", locationName ?? "assigned"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ast.asset", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ast.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ast.input.invalid", m));
}
