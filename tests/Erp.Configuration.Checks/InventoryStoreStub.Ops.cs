using Erp.Core.Modules.Inventory.Contracts;

namespace Erp.Core.Modules.Inventory.Contracts;

internal sealed partial class InventoryStoreStub
{
    public Dictionary<Guid, StockTransferDto> Trfs { get; } = [];
    public Dictionary<Guid, StockAdjustmentDto> Adjs { get; } = [];
    public Dictionary<Guid, PhysicalCountDto> Cnts { get; } = [];
    public Dictionary<Guid, TransferDocumentDto> Docs { get; } = [];

    public Task<IReadOnlyList<CostBookPolicyDto>> ListCostPoliciesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CostBookPolicyDto>>(Pols.Values.ToList());
    public Task<CostBookPolicyDto?> GetCostPolicyAsync(Guid id, CancellationToken ct) => Task.FromResult(Pols.GetValueOrDefault(id));
    public Task InsertCostPolicyAsync(CostBookPolicyDto p, CancellationToken ct) { Pols[p.Id] = p; return Task.CompletedTask; }
    public Task ActivateCostPolicyAsync(CostBookPolicyDto p, Guid ab, CancellationToken ct) { Pols[p.Id] = p with { Status = "active", ApprovedBy = ab, Version = p.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<CostRunDto>> ListCostRunsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CostRunDto>>(Runs);
    public Task<CostRunDto?> FindCostRunAsync(string pk, string rk, CancellationToken ct) => Task.FromResult(Runs.FirstOrDefault(x => x.PeriodKey == pk && x.RunKind == rk));
    public Task InsertCostRunAsync(CostRunDto r, decimal d, Guid by, CancellationToken ct) { Runs.Add(r); return Task.CompletedTask; }

    public Task<IReadOnlyList<StockTransferDto>> ListTransfersAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<StockTransferDto>>(Trfs.Values.ToList());
    public Task<StockTransferDto?> GetTransferAsync(Guid id, CancellationToken ct) => Task.FromResult(Trfs.GetValueOrDefault(id));
    public Task InsertTransferAsync(StockTransferDto t, decimal q, decimal u, CancellationToken ct) { Trfs[t.Id] = t; return Task.CompletedTask; }
    public Task UpdateTransferAsync(StockTransferDto t, CancellationToken ct) { Trfs[t.Id] = t with { Version = t.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<StockAdjustmentDto>> ListAdjustmentsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<StockAdjustmentDto>>(Adjs.Values.ToList());
    public Task<StockAdjustmentDto?> GetAdjustmentAsync(Guid id, CancellationToken ct) => Task.FromResult(Adjs.GetValueOrDefault(id));
    public Task InsertAdjustmentAsync(StockAdjustmentDto a, decimal q, decimal u, decimal v, CancellationToken ct) { Adjs[a.Id] = a; return Task.CompletedTask; }
    public Task UpdateAdjustmentAsync(StockAdjustmentDto a, CancellationToken ct) { Adjs[a.Id] = a with { Version = a.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<PhysicalCountDto>> ListCountsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PhysicalCountDto>>(Cnts.Values.ToList());
    public Task<PhysicalCountDto?> GetCountAsync(Guid id, CancellationToken ct) => Task.FromResult(Cnts.GetValueOrDefault(id));
    public Task InsertCountAsync(PhysicalCountDto c, decimal s, decimal u, CancellationToken ct) { Cnts[c.Id] = c; return Task.CompletedTask; }
    public Task UpdateCountAsync(PhysicalCountDto c, decimal s, decimal? q, decimal? v, CancellationToken ct) { Cnts[c.Id] = c with { Version = c.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<TransferDocumentDto>> ListTransferDocsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<TransferDocumentDto>>(Docs.Values.ToList());
    public Task<TransferDocumentDto?> GetTransferDocAsync(Guid id, CancellationToken ct) => Task.FromResult(Docs.GetValueOrDefault(id));
    public Task<TransferDocumentDto?> FindTransferDocByRefAsync(string rr, CancellationToken ct) => Task.FromResult(Docs.Values.FirstOrDefault(x => x.RequestRef == rr));
    public Task InsertTransferDocAsync(TransferDocumentDto d, CancellationToken ct) { Docs[d.Id] = d; return Task.CompletedTask; }
    public Task UpdateTransferDocAsync(TransferDocumentDto d, CancellationToken ct) { Docs[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
}
