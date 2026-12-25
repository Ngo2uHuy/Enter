using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.BuildingBlocks.Paging;
using Erp.Core.Modules.VerpPractices.Application;
using Erp.Core.Modules.VerpPractices.Contracts;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Configuration.Checks
{
    [Capability("INV-02"), Capability("MFG-04"), Capability("QMS-02"), Capability("SAL-05")]
    internal static class VerpPracticesPolicyChecks
    {
        public static Task RunAsync() => Erp.Core.Modules.VerpPractices.Contracts.VerpBusinessRulesChecks.RunAsync();
    }
}

namespace Erp.Core.Modules.VerpPractices.Contracts
{
    internal static class VerpBusinessRulesChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Co(int a) => acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(a)), "verp-bp"));
            Co(3);
            var clk = new StubClock();
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(clk);
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var st = new VerpStub();
            var svc = new VerpPracticesService(tx, st, perm, acc, ids, clk, aud, idem);

            // 1. Material reservation partial allocation + shortage + release + substitute conversion
            var res = await svc.CreateReservationAsync("RES-01", "production_order", "LSX-01", "WH-01", "SKU-001", 3, "100", "65", new(2026, 12, 30), null, default);
            Assert(res.ReservedQty == "65" && res.ShortageQty == "35" && res.Status == "partial", "BP-03/11 partial reservation computes exact shortage.");
            var rel = await svc.ReleaseReservationAsync(res.Id, res.Version, default);
            Assert(rel.Status == "released" && rel.ReservedQty == "0", "Releasing reservation frees held stock.");
            await RejectAsync(() => svc.AddSubstituteAsync("SKU-001", "SKU-001", "1", 1, default), "inv.substitute.self_reference");
            var sub = await svc.AddSubstituteAsync("SKU-001", "SKU-002", "1.25", 1, default);
            Assert(VerpBusinessMath.ComputeSubstituteQty(40m, 1.25m) == 50m && sub.PriorityOrder == 1, "Substitute decimal conversion exact.");

            // 2. Production order material snapshot: net cost subtracting returns, excluding WIP transfers, generation + stale disclosure
            var s1 = await svc.ComputeMaterialSnapshotAsync("LSX-01", "SKU-001", "100", "90", "10", "15", "8000000", "95000", default);
            Assert(s1.GenerationNo == 1 && s1.NetConsumedQty == "80" && s1.UnitCost == "100000" && !s1.IsStale, "BP-10 net consumed = issued - returned (excluding WIP transfer).");
            var s2 = await svc.ComputeMaterialSnapshotAsync("LSX-01", "SKU-001", "100", "95", "10", "15", "8500000", "95000", default);
            Assert(s2.GenerationNo == 2 && st.Snapshots[s1.Id].IsStale && !s2.IsStale, "BP-10 recomputation increments generation and marks prior snapshot stale.");

            // 3. QC inspection batch: bottleneck MIN(passed), MAX(failed) distinct units + SoD disposition
            var qc = await svc.RecordQcBatchAsync("QC-B01", "production_process", "quantity_summary", "SKU-001", "LOT-01", "G2", "50",
                [new("DIM-01", "48", "2"), new("SURF-01", "45", "5")], default);
            Assert(qc.PassedQty == "45" && qc.BatchNonconformingQty == "5" && qc.Disposition == "quarantine", "BP-11 QC bottleneck aggregates MIN(passed)=45, MAX(failed)=5 and auto-quarantines.");
            await RejectAsync(() => svc.ApproveQcBatchDispositionAsync(qc.Id, qc.Version, "rework", default), "iam.sod.same_actor");
            Co(4);
            var qcApp = await svc.ApproveQcBatchDispositionAsync(qc.Id, qc.Version, "rework", default);
            Assert(qcApp.Disposition == "rework", "Independent QC approver approves rework disposition.");

            // 4. Sales order priority & per-line fulfillment progress (BP-01)
            await RejectAsync(() => svc.UpsertOrderProgressAsync("SO-01", 1, "SKU-001", 3, "100", "100", "40", "50", new(2026, 12, 31), default), "sal.progress.invoiced_exceeds_delivered");
            var prog = await svc.UpsertOrderProgressAsync("SO-01", 1, "SKU-001", 3, "100", "60", "40", "40", new(2026, 12, 31), default);
            Assert(prog.FulfillmentStatus == "partial", "BP-01 tracks ordered=100, delivered=40, invoiced=40 as partial.");
        }

        private sealed class VerpStub : IVerpPracticesStore
        {
            public Dictionary<Guid, MaterialReservationDto> Reservations { get; } = [];
            public Dictionary<Guid, ProductionMaterialSnapshotDto> Snapshots { get; } = [];
            public Dictionary<Guid, QcInspectionBatchDto> Batches { get; } = [];
            public Task<PagedResult<MaterialReservationDto>> ListReservationsAsync(PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<MaterialReservationDto>(Reservations.Values.ToList(), null));
            public Task<MaterialReservationDto?> GetReservationAsync(Guid id, CancellationToken ct) => Task.FromResult(Reservations.GetValueOrDefault(id));
            public Task InsertReservationAsync(MaterialReservationDto d, decimal rq, decimal rs, decimal cs, decimal sh, CancellationToken ct) { Reservations[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateReservationAsync(MaterialReservationDto d, decimal rs, decimal cs, decimal sh, CancellationToken ct) { Reservations[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<PagedResult<ProductSubstituteDto>> ListSubstitutesAsync(PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<ProductSubstituteDto>([], null));
            public Task InsertSubstituteAsync(ProductSubstituteDto d, decimal r, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task<PagedResult<ProductionMaterialSnapshotDto>> ListSnapshotsAsync(string? po, PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<ProductionMaterialSnapshotDto>(Snapshots.Values.ToList(), null));
            public Task<int> GetLatestSnapshotGenerationAsync(string po, string ic, CancellationToken ct) => Task.FromResult(Snapshots.Values.Where(x => x.ProductionOrderNo == po && x.ItemCode == ic).Select(x => x.GenerationNo).DefaultIfEmpty(0).Max());
            public Task MarkPriorSnapshotsStaleAsync(string po, string ic, CancellationToken ct) { foreach (var k in Snapshots.Keys.ToList()) if (Snapshots[k].ProductionOrderNo == po && Snapshots[k].ItemCode == ic) Snapshots[k] = Snapshots[k] with { IsStale = true }; return Task.CompletedTask; }
            public Task InsertSnapshotAsync(ProductionMaterialSnapshotDto d, decimal p, decimal i, decimal r, decimal w, decimal n, decimal c, decimal u, Guid by, CancellationToken ct) { Snapshots[d.Id] = d; return Task.CompletedTask; }
            public Task<PagedResult<QcInspectionBatchDto>> ListQcBatchesAsync(PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<QcInspectionBatchDto>(Batches.Values.ToList(), null));
            public Task<QcInspectionBatchDto?> GetQcBatchAsync(Guid id, CancellationToken ct) => Task.FromResult(Batches.GetValueOrDefault(id));
            public Task InsertQcBatchAsync(QcInspectionBatchDto d, decimal iq, decimal pq, decimal nq, CancellationToken ct) { Batches[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateQcBatchAsync(QcInspectionBatchDto d, CancellationToken ct) { Batches[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<PagedResult<OrderPriorityProgressDto>> ListOrderProgressAsync(PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<OrderPriorityProgressDto>([], null));
            public Task<OrderPriorityProgressDto?> GetOrderProgressAsync(Guid id, CancellationToken ct) => Task.FromResult<OrderPriorityProgressDto?>(null);
            public Task InsertOrderProgressAsync(OrderPriorityProgressDto d, decimal o, decimal r, decimal del, decimal inv, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateOrderProgressAsync(OrderPriorityProgressDto d, decimal r, decimal del, decimal inv, CancellationToken ct) => Task.CompletedTask;
        }
    }
}
