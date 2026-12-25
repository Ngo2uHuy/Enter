using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.EnterpriseExtensions.Application;
using Erp.Core.Modules.EnterpriseExtensions.Contracts;
using Erp.Core.Modules.EnterpriseGroup.Application;
using Erp.Core.Modules.EnterpriseGroup.Contracts;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Configuration.Checks
{
    [Capability("ICO-01"), Capability("CON-05"), Capability("EPM-05"), Capability("FND-08"), Capability("DOC-07"), Capability("IAM-09"), Capability("TAX-13")]
    internal static class EPolicyChecks
    {
        public static async Task RunAsync()
        {
            await EnterpriseGroupPolicyChecks.RunAsync().ConfigureAwait(false);
            await EnterpriseExtensionsPolicyChecks.RunAsync().ConfigureAwait(false);
        }
    }
}

namespace Erp.Core.Modules.EnterpriseGroup.Contracts
{
    internal static class EnterpriseGroupPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Co(int a) => acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(a)), "e-grp"));
            void Ten(int a) => acc.Set(ExecutionScope.ForTenant(new(Id(1)), new(Id(a)), "e-grp"));
            Co(3);
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var st = new GrpStub();
            var svc = new EnterpriseGroupService(tx, st, perm, acc, ids, aud, idem);
            await RejectAsync(() => svc.CreateIcTransactionAsync("IC-1", "mirrored_order", Id(2), "VND", "100", "100", default), "ico.same_company");
            var ic = await svc.CreateIcTransactionAsync("IC-1", "mirrored_order", Id(9), "VND", "100", "100", default);
            await RejectAsync(() => svc.ApproveIcSettlementAsync(ic.Id, ic.Version, default), "iam.sod.same_actor");
            Co(4);
            var icApp = await svc.ApproveIcSettlementAsync(ic.Id, ic.Version, default);
            Assert(icApp.Status == "settled", "ICO-07 independent settlement approved.");

            Ten(3);
            await RejectAsync(() => svc.SubmitConsolidationPackageAsync("GRP-1", "2026-12", Id(2), "80", "VND", "VND", "0", "1000", "900", "200", default), "con.elimination.unbalanced");
            var pkg = await svc.SubmitConsolidationPackageAsync("GRP-1", "2026-12", Id(2), "80", "VND", "VND", "0", "1000", "1000", "200", default);
            await RejectAsync(() => svc.ApproveConsolidationPackageAsync(pkg.Id, pkg.Version, default), "iam.sod.same_actor");
            Ten(4);
            var pkgA = await svc.ApproveConsolidationPackageAsync(pkg.Id, pkg.Version, default);
            Assert(pkgA.Status == "approved", "CON-07 independent consolidation approval.");
        }

        private sealed class GrpStub : IEnterpriseGroupStore
        {
            public Dictionary<Guid, IcTransactionDto> Ics { get; } = [];
            public Dictionary<Guid, ConPackageDto> Pkgs { get; } = [];
            public Task<IReadOnlyList<IcTransactionDto>> ListIcAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<IcTransactionDto>>(Ics.Values.ToList());
            public Task<IcTransactionDto?> GetIcAsync(Guid id, CancellationToken ct) => Task.FromResult(Ics.GetValueOrDefault(id));
            public Task InsertIcAsync(IcTransactionDto d, decimal dt, decimal df, CancellationToken ct) { Ics[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateIcAsync(IcTransactionDto d, CancellationToken ct) { Ics[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<ConPackageDto>> ListPackagesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ConPackageDto>>(Pkgs.Values.ToList());
            public Task<ConPackageDto?> GetPackageAsync(Guid id, CancellationToken ct) => Task.FromResult(Pkgs.GetValueOrDefault(id));
            public Task InsertPackageAsync(ConPackageDto d, decimal o, decimal c, decimal dr, decimal cr, decimal n, CancellationToken ct) { Pkgs[d.Id] = d; return Task.CompletedTask; }
            public Task UpdatePackageAsync(ConPackageDto d, CancellationToken ct) { Pkgs[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<EpmScenarioDto>> ListScenariosAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<EpmScenarioDto>>([]);
            public Task<EpmScenarioDto?> GetScenarioAsync(Guid id, CancellationToken ct) => Task.FromResult<EpmScenarioDto?>(null);
            public Task InsertScenarioAsync(EpmScenarioDto d, decimal r, decimal e, decimal c, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateScenarioAsync(EpmScenarioDto d, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<GrcRiskControlDto>> ListRiskControlsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<GrcRiskControlDto>>([]);
            public Task<GrcRiskControlDto?> GetRiskControlAsync(Guid id, CancellationToken ct) => Task.FromResult<GrcRiskControlDto?>(null);
            public Task InsertRiskControlAsync(GrcRiskControlDto d, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateRiskControlAsync(GrcRiskControlDto d, CancellationToken ct) => Task.CompletedTask;
        }
    }
}

namespace Erp.Core.Modules.EnterpriseExtensions.Contracts
{
    internal static class EnterpriseExtensionsPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Co(int a) => acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(a)), "e-ext"));
            void Ten(int a) => acc.Set(ExecutionScope.ForTenant(new(Id(1)), new(Id(a)), "e-ext"));
            Ten(3);
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var st = new EntStub();
            var svc = new EnterpriseExtensionsService(tx, st, perm, acc, ids, aud, idem);
            await RejectAsync(() => svc.RegisterPlacementAsync("CELL-VN-01", "vn-hanoi", 60, true, default), "doc.retention.below_statutory_min");
            var plc = await svc.RegisterPlacementAsync("CELL-VN-01", "vn-hanoi", 120, true, default);
            await RejectAsync(() => svc.TransitionPlacementAsync(plc.Id, plc.Version, 99, "draining", default), "fnd.routing.stale_version");
            await RejectAsync(() => svc.TransitionPlacementAsync(plc.Id, plc.Version, 1, "offboarding", default), "fnd.offboard.legal_hold_active");

            Co(3);
            var bg = await svc.RequestBreakGlassAsync(Id(5), "fin.period.reopen", "Emergency year-end fix", 60, default);
            await RejectAsync(() => svc.ApproveBreakGlassAsync(bg.Id, bg.Version, default), "iam.sod.same_actor");
            Co(5);
            await RejectAsync(() => svc.ApproveBreakGlassAsync(bg.Id, bg.Version, default), "iam.sod.same_actor");
            Co(4);
            var bgA = await svc.ApproveBreakGlassAsync(bg.Id, bg.Version, default);
            Assert(bgA.Status == "active", "IAM-09 independent break-glass approval.");

            var tp = await svc.CreateLedgerItemAsync("TAX-13", "transfer_pricing", "TP-2026-01", "VND", "500000000", "0", default);
            Assert(tp.Status == "pending_legal_binding", "TAX-13 ND255/2026 remains fail-closed pending legal binding.");
        }

        private sealed class EntStub : IEnterpriseExtensionsStore
        {
            public Dictionary<Guid, TenantCellPlacementDto> Plcs { get; } = [];
            public Dictionary<Guid, BreakGlassGrantDto> Bgs { get; } = [];
            public Task<IReadOnlyList<TenantCellPlacementDto>> ListPlacementsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<TenantCellPlacementDto>>(Plcs.Values.ToList());
            public Task<TenantCellPlacementDto?> GetPlacementAsync(Guid id, CancellationToken ct) => Task.FromResult(Plcs.GetValueOrDefault(id));
            public Task InsertPlacementAsync(TenantCellPlacementDto d, Guid by, CancellationToken ct) { Plcs[d.Id] = d; return Task.CompletedTask; }
            public Task UpdatePlacementAsync(TenantCellPlacementDto d, Guid by, CancellationToken ct) { Plcs[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<BreakGlassGrantDto?> GetBreakGlassAsync(Guid id, CancellationToken ct) => Task.FromResult(Bgs.GetValueOrDefault(id));
            public Task InsertBreakGlassAsync(BreakGlassGrantDto d, CancellationToken ct) { Bgs[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateBreakGlassAsync(BreakGlassGrantDto d, CancellationToken ct) { Bgs[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<EnterpriseLedgerItemDto>> ListLedgerItemsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<EnterpriseLedgerItemDto>>([]);
            public Task<EnterpriseLedgerItemDto?> GetLedgerItemAsync(Guid id, CancellationToken ct) => Task.FromResult<EnterpriseLedgerItemDto?>(null);
            public Task InsertLedgerItemAsync(EnterpriseLedgerItemDto d, decimal p, decimal a, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateLedgerItemAsync(EnterpriseLedgerItemDto d, CancellationToken ct) => Task.CompletedTask;
        }
    }
}
