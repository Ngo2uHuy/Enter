using Erp.Core.Modules.Assets.Application;

namespace Erp.Core.Modules.Assets.Contracts;

internal sealed class AssetStoreStub : IAssetStore
{
    private readonly Dictionary<Guid, DepreciationPolicyDto> _pol = [];
    private readonly Dictionary<Guid, FixedAssetDto> _fa = [];
    private readonly Dictionary<Guid, DepreciationRunDto> _dep = [];
    private readonly Dictionary<Guid, AssetDisposalDto> _disp = [];
    private readonly Dictionary<Guid, PrepaidToolItemDto> _prep = [];

    public Task<IReadOnlyList<DepreciationPolicyDto>> ListPoliciesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<DepreciationPolicyDto>>(_pol.Values.ToList());
    public Task<DepreciationPolicyDto?> GetPolicyAsync(Guid id, CancellationToken ct) => Task.FromResult(_pol.GetValueOrDefault(id));
    public Task InsertPolicyAsync(DepreciationPolicyDto p, decimal rr, CancellationToken ct) { _pol[p.Id] = p; return Task.CompletedTask; }
    public Task ActivatePolicyAsync(DepreciationPolicyDto p, Guid by, CancellationToken ct) { _pol[p.Id] = p with { Status = "active", ApprovedBy = by, Version = p.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<FixedAssetDto>> ListAssetsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<FixedAssetDto>>(_fa.Values.ToList());
    public Task<FixedAssetDto?> GetAssetAsync(Guid id, CancellationToken ct) => Task.FromResult(_fa.GetValueOrDefault(id));
    public Task InsertAssetAsync(FixedAssetDto a, decimal c, decimal r, CancellationToken ct) { _fa[a.Id] = a; return Task.CompletedTask; }
    public Task UpdateAssetAsync(FixedAssetDto a, decimal acc, CancellationToken ct) { _fa[a.Id] = a with { AccumulatedDepreciation = acc.ToString(System.Globalization.CultureInfo.InvariantCulture), Version = a.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<DepreciationRunDto>> ListDepRunsAsync(Guid? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<DepreciationRunDto>>(_dep.Values.Where(x => a is null || x.AssetId == a).ToList());
    public Task<DepreciationRunDto?> FindDepRunAsync(Guid a, string pk, CancellationToken ct) => Task.FromResult(_dep.Values.FirstOrDefault(x => x.AssetId == a && x.PeriodKey == pk));
    public Task InsertDepRunAsync(DepreciationRunDto r, decimal amt, CancellationToken ct) { _dep[r.Id] = r; return Task.CompletedTask; }
    public Task<IReadOnlyList<AssetDisposalDto>> ListDisposalsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<AssetDisposalDto>>(_disp.Values.ToList());
    public Task<AssetDisposalDto?> GetDisposalAsync(Guid id, CancellationToken ct) => Task.FromResult(_disp.GetValueOrDefault(id));
    public Task InsertDisposalAsync(AssetDisposalDto d, decimal p, decimal c, decimal n, decimal g, CancellationToken ct) { _disp[d.Id] = d; return Task.CompletedTask; }
    public Task UpdateDisposalAsync(AssetDisposalDto d, CancellationToken ct) { _disp[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<PrepaidToolItemDto>> ListPrepaidItemsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PrepaidToolItemDto>>(_prep.Values.ToList());
    public Task<PrepaidToolItemDto?> GetPrepaidItemAsync(Guid id, CancellationToken ct) => Task.FromResult(_prep.GetValueOrDefault(id));
    public Task InsertPrepaidItemAsync(PrepaidToolItemDto p, decimal t, CancellationToken ct) { _prep[p.Id] = p; return Task.CompletedTask; }
    public Task UpdatePrepaidItemAsync(PrepaidToolItemDto p, decimal a, CancellationToken ct) { _prep[p.Id] = p with { AllocatedAmount = a.ToString(System.Globalization.CultureInfo.InvariantCulture), Version = p.Version + 1 }; return Task.CompletedTask; }
}
