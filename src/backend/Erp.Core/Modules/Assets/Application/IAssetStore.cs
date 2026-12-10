using Erp.Core.Modules.Assets.Contracts;

namespace Erp.Core.Modules.Assets.Application;

public interface IAssetStore
{
    Task<IReadOnlyList<DepreciationPolicyDto>> ListPoliciesAsync(int limit, CancellationToken ct);
    Task<DepreciationPolicyDto?> GetPolicyAsync(Guid id, CancellationToken ct);
    Task InsertPolicyAsync(DepreciationPolicyDto p, decimal residualRate, CancellationToken ct);
    Task ActivatePolicyAsync(DepreciationPolicyDto p, Guid approvedBy, CancellationToken ct);
    Task<IReadOnlyList<FixedAssetDto>> ListAssetsAsync(int limit, CancellationToken ct);
    Task<FixedAssetDto?> GetAssetAsync(Guid id, CancellationToken ct);
    Task InsertAssetAsync(FixedAssetDto a, decimal cost, decimal residual, CancellationToken ct);
    Task UpdateAssetAsync(FixedAssetDto a, decimal accumulated, CancellationToken ct);
    Task<IReadOnlyList<DepreciationRunDto>> ListDepRunsAsync(Guid? assetId, int limit, CancellationToken ct);
    Task<DepreciationRunDto?> FindDepRunAsync(Guid assetId, string periodKey, CancellationToken ct);
    Task InsertDepRunAsync(DepreciationRunDto r, decimal amt, CancellationToken ct);
    Task<IReadOnlyList<AssetDisposalDto>> ListDisposalsAsync(int limit, CancellationToken ct);
    Task<AssetDisposalDto?> GetDisposalAsync(Guid id, CancellationToken ct);
    Task InsertDisposalAsync(AssetDisposalDto d, decimal proceeds, decimal cost, decimal nbv, decimal gainLoss, CancellationToken ct);
    Task UpdateDisposalAsync(AssetDisposalDto d, CancellationToken ct);
    Task<IReadOnlyList<PrepaidToolItemDto>> ListPrepaidItemsAsync(int limit, CancellationToken ct);
    Task<PrepaidToolItemDto?> GetPrepaidItemAsync(Guid id, CancellationToken ct);
    Task InsertPrepaidItemAsync(PrepaidToolItemDto p, decimal total, CancellationToken ct);
    Task UpdatePrepaidItemAsync(PrepaidToolItemDto p, decimal allocated, CancellationToken ct);
}
