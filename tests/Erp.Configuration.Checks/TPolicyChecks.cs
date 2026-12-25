using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.GlobalTier.Application;
using Erp.Core.Modules.GlobalTier.Contracts;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Configuration.Checks
{
    [Capability("FND-10"), Capability("CON-10"), Capability("EXT-08"), Capability("ICO-08")]
    internal static class TPolicyChecks
    {
        public static Task RunAsync() => GlobalTierPolicyChecks.RunAsync();
    }
}

namespace Erp.Core.Modules.GlobalTier.Contracts
{
    internal static class GlobalTierPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Ten(int a) => acc.Set(ExecutionScope.ForTenant(new(Id(1)), new(Id(a)), "t-global"));
            void Co(int a) => acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(a)), "t-global"));
            Ten(3);
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var st = new GlobalStub();
            var svc = new GlobalTierService(tx, st, perm, acc, ids, aud, idem);

            var res = await svc.CreateResidencyPolicyAsync("VN-ONLY", "vn-hanoi,vn-hcm", "general", true, default);
            Assert(res.Status == "active", "FND-10 data residency policy created.");
            await RejectAsync(() => svc.CreateAiPolicyAsync("us-east-1", true, false, "10000000", false, "self_assessment", default), "global.residency.violation");
            var ai = await svc.CreateAiPolicyAsync("vn-hanoi", true, false, "10000000", false, "self_assessment", default);
            Assert(ai.AssessmentKind == "self_assessment", "EXT-08/GRC-08 AI policy inside allowed region accepted.");

            await RejectAsync(() => svc.CreateRestatementPackAsync("BOARD-2026", "2026-12", 1, "sha256:0123456789abcdef", null, "1000", default), "con.restatement.reason_required");
            var pack = await svc.CreateRestatementPackAsync("BOARD-2026", "2026-12", 1, "sha256:0123456789abcdef", "IFRS equity adjustment", "1000", default);
            await RejectAsync(() => svc.ApproveAndLockRestatementAsync(pack.Id, pack.Version, default), "iam.sod.same_actor");
            Ten(4);
            var locked = await svc.ApproveAndLockRestatementAsync(pack.Id, pack.Version, default);
            Assert(locked.Status == "locked", "CON-10 independent restatement lock.");

            Co(3);
            await RejectAsync(() => svc.RecordCrossCellEventAsync("ICO-08", "ic-cell-1", 1, "sha256:0123456789abcdef", "eu-west-1", default), "global.residency.violation");
            var ev = await svc.RecordCrossCellEventAsync("ICO-08", "ic-cell-1", 1, "sha256:0123456789abcdef", "vn-hcm", default);
            Assert(ev.Status == "reconciled", "ICO-08/FND-10 cross-cell event inside residency accepted.");
        }

        private sealed class GlobalStub : IGlobalTierStore
        {
            public DataResidencyPolicyDto? ActiveRes { get; set; }
            public Dictionary<Guid, GroupRestatementPackDto> Packs { get; } = [];
            public Task<IReadOnlyList<DataResidencyPolicyDto>> ListResidencyAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<DataResidencyPolicyDto>>(ActiveRes is null ? [] : [ActiveRes]);
            public Task<DataResidencyPolicyDto?> GetActiveResidencyAsync(CancellationToken ct) => Task.FromResult(ActiveRes);
            public Task InsertResidencyAsync(DataResidencyPolicyDto d, Guid by, CancellationToken ct) { ActiveRes = d; return Task.CompletedTask; }
            public Task<IReadOnlyList<GroupRestatementPackDto>> ListRestatementsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<GroupRestatementPackDto>>(Packs.Values.ToList());
            public Task<GroupRestatementPackDto?> GetRestatementAsync(Guid id, CancellationToken ct) => Task.FromResult(Packs.GetValueOrDefault(id));
            public Task InsertRestatementAsync(GroupRestatementPackDto d, decimal eq, CancellationToken ct) { Packs[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateRestatementAsync(GroupRestatementPackDto d, CancellationToken ct) { Packs[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<AiGovernancePolicyDto>> ListAiPoliciesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<AiGovernancePolicyDto>>([]);
            public Task InsertAiPolicyAsync(AiGovernancePolicyDto d, decimal b, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<CrossCellEventDto>> ListCrossCellEventsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CrossCellEventDto>>([]);
            public Task InsertCrossCellEventAsync(CrossCellEventDto d, Guid by, CancellationToken ct) => Task.CompletedTask;
        }
    }
}
