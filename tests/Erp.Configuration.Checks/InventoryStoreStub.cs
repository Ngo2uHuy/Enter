using Erp.BuildingBlocks.Numerics;
using Erp.Core.Modules.Inventory.Application;
using Erp.Core.Modules.Inventory.Contracts;

namespace Erp.Core.Modules.Inventory.Contracts;

internal sealed partial class InventoryStoreStub : IInventoryStore
{
    public Dictionary<(Guid, Guid), StockBalanceDto> Bals { get; } = [];
    public List<StockMovementDto> Movs { get; } = [];
    public Dictionary<(string, Guid, long, string), StockMovementDto> MovReg { get; } = [];
    public List<StockReservationDto> Res { get; } = [];
    public List<CostLayerDto> Layers { get; } = [];
    public Dictionary<Guid, CostBookPolicyDto> Pols { get; } = [];
    public List<CostRunDto> Runs { get; } = [];
    private long _seq;

    public Task<IReadOnlyList<StockBalanceDto>> ListBalancesAsync(Guid? w, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<StockBalanceDto>>(Bals.Values.ToList());
    public Task<StockBalanceDto?> GetBalanceAsync(Guid w, Guid i, CancellationToken ct) => Task.FromResult(Bals.GetValueOrDefault((w, i)));
    public Task UpsertBalanceAsync(Guid w, Guid i, decimal oh, decimal r, decimal t, decimal v, decimal a, string c, CancellationToken ct)
    {
        var ver = Bals.TryGetValue((w, i), out var ex) ? ex.Version + 1 : 1;
        Bals[(w, i)] = new(w, i, DecimalText.Format(oh), DecimalText.Format(r), DecimalText.Format(Math.Max(0m, oh - r)), DecimalText.Format(t), DecimalText.Format(v), DecimalText.Format(a), c, ver);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StockMovementDto>> ListMovementsAsync(Guid? w, Guid? i, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<StockMovementDto>>(Movs);
    public Task<StockMovementDto?> FindMovementBySourceAsync(string st, Guid sid, long ln, string p, CancellationToken ct) => Task.FromResult(MovReg.GetValueOrDefault((st, sid, ln, p)));
    public Task<long> NextMovementSeqAsync(Guid w, Guid i, CancellationToken ct) => Task.FromResult(++_seq);
    public Task InsertMovementAsync(StockMovementDto m, decimal q, decimal u, decimal t, string p, CancellationToken ct) { Movs.Add(m); MovReg[(m.SourceType, m.SourceId, m.SourceLineNo, p)] = m; return Task.CompletedTask; }

    public Task<IReadOnlyList<StockReservationDto>> ListReservationsAsync(Guid? w, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<StockReservationDto>>(Res);
    public Task<StockReservationDto?> GetReservationAsync(Guid id, CancellationToken ct) => Task.FromResult(Res.FirstOrDefault(x => x.Id == id));
    public Task<StockReservationDto?> FindReservationBySourceAsync(string st, Guid sid, long ln, CancellationToken ct) => Task.FromResult(Res.FirstOrDefault(x => x.SourceType == st && x.SourceId == sid && x.SourceLineNo == ln));
    public Task InsertReservationAsync(StockReservationDto r, decimal q, CancellationToken ct) { Res.Add(r); return Task.CompletedTask; }
    public Task UpdateReservationAsync(StockReservationDto r, decimal fq, CancellationToken ct) { Res.RemoveAll(x => x.Id == r.Id); Res.Add(r with { FulfilledQty = DecimalText.Format(fq), Version = r.Version + 1 }); return Task.CompletedTask; }

    public Task<IReadOnlyList<CostLayerDto>> ListOpenLayersAsync(Guid w, Guid i, CancellationToken ct) => Task.FromResult<IReadOnlyList<CostLayerDto>>(Layers.Where(x => x.WarehouseId == w && x.ItemId == i && DecimalText.TryParse(x.RemainingQty, 8, 20, out var q) && q > 0m).OrderBy(x => x.PostingDate).ThenBy(x => x.Seq).ToList());
    public Task InsertLayerAsync(CostLayerDto l, decimal u, decimal q, decimal v, CancellationToken ct) { Layers.Add(l); return Task.CompletedTask; }
    public Task UpdateLayerAsync(Guid id, long ver, decimal rq, decimal rv, CancellationToken ct) { var idx = Layers.FindIndex(x => x.Id == id); if (idx >= 0) Layers[idx] = Layers[idx] with { RemainingQty = DecimalText.Format(rq), RemainingValue = DecimalText.Format(rv), Version = ver + 1 }; return Task.CompletedTask; }
}
