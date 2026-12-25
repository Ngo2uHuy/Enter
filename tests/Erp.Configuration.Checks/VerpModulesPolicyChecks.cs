using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.BuildingBlocks.Paging;
using Erp.Core.Modules.VerpModules.Application;
using Erp.Core.Modules.VerpModules.Contracts;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Configuration.Checks
{
    [Capability("PUR-02"), Capability("INV-02"), Capability("MFG-05"), Capability("CST-04"), Capability("HRM-05"), Capability("PAY-02")]
    internal static class VerpModulesPolicyChecks
    {
        public static Task RunAsync() => Erp.Core.Modules.VerpModules.Contracts.VerpPerModuleRulesChecks.RunAsync();
    }
}

namespace Erp.Core.Modules.VerpModules.Contracts
{
    internal static class VerpPerModuleRulesChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Co(int a) => acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(a)), "verp-mod"));
            Co(3);
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var st = new ModStub();
            var svc = new VerpModulesService(tx, st, perm, acc, ids, aud, idem);

            // 1. PUR-02/03: PO Assignment + 2-step check/approve SoD
            var po = await svc.CreatePoAssignmentAsync("PA-01", "SUG-01", "SUP-01", Id(8), "VND", "1000000", "50000", "10000", "100000", default);
            Assert(po.TotalLanded == "1160000", "PO quote computes exact total landed.");
            await RejectAsync(() => svc.CheckOrApprovePoAssignmentAsync(po.Id, po.Version, "check", default), "iam.sod.same_actor");
            Co(4);
            var checkedPo = await svc.CheckOrApprovePoAssignmentAsync(po.Id, po.Version, "check", default);
            await RejectAsync(() => svc.CheckOrApprovePoAssignmentAsync(checkedPo.Id, checkedPo.Version, "approve", default), "iam.sod.same_actor");
            Co(5);
            var approvedPo = await svc.CheckOrApprovePoAssignmentAsync(checkedPo.Id, checkedPo.Version, "approve", default);
            Assert(approvedPo.Status == "approved", "2-step check/approve SoD enforced.");

            // 2. Stock Package Split & Merge Conservation
            Co(3);
            var pkg = await svc.CreatePackageAsync("PKG-01", "WH-1", "Z1/A1/B1", "SKU-01", "100", "10", null, default);
            await RejectAsync(() => svc.SplitPackageAsync(pkg.Id, pkg.Version, "100", "PKG-01A", "PKG-01B", default), "inv.package.invalid_split");
            var children = await svc.SplitPackageAsync(pkg.Id, pkg.Version, "40", "PKG-01A", "PKG-01B", default);
            Assert(children[0].PrimaryQty == "40" && children[1].PrimaryQty == "60", "Package split conserves exact quantity.");
            var merged = await svc.MergePackagesAsync(children[0].Id, children[0].Version, children[1].Id, children[1].Version, "PKG-M1", default);
            Assert(merged.PrimaryQty == "100", "Package merge conserves exact quantity.");

            // 3. MFG Inter-Step Handover with Independent Acceptance
            var ho = await svc.CreateHandoverAsync("HO-01", "LSX-01", "CUT", "SEW", "SEMI-01", "50", default);
            await RejectAsync(() => svc.AcceptHandoverAsync(ho.Id, ho.Version, "50", default), "iam.sod.same_actor");
            Co(4);
            await RejectAsync(() => svc.AcceptHandoverAsync(ho.Id, ho.Version, "55", default), "mfg.handover.exceeds_sent");
            var hoAcc = await svc.AcceptHandoverAsync(ho.Id, ho.Version, "48", default);
            Assert(hoAcc.Status == "accepted" && hoAcc.AcceptedQty == "48", "Handover accepted independently <= sent qty.");

            // 4. Accountancy Product Cost Calc & Invoice Clearing
            Co(3);
            var cost = await svc.CalculateProductCostAsync("COST-01", "2026-12", "FG-01", "100", "5000000", "2000000", "1000000", default);
            Assert(cost.TotalCost == "8000000" && cost.UnitCost == "80000", "Product cost calc exact.");
            var clr = await svc.CreateInvoiceClearingAsync("CLR-01", "PT-01", "AR-01", "AP-01", "VND", "500000", default);
            await RejectAsync(() => svc.ApproveInvoiceClearingAsync(clr.Id, clr.Version, default), "iam.sod.same_actor");

            // 5. HRM Attendance Summary: blocks approval with unresolved missing punches
            var attBad = await svc.RecordAttendanceSummaryAsync("EMP-01", "2026-12", "26", "24", "4", "1", "1", "0", 2, default);
            Co(4);
            await RejectAsync(() => svc.ApproveAttendanceAsync(attBad.Id, attBad.Version, default), "hrm.attendance.unresolved_missing_punch");
            Co(3);
            var attOk = await svc.RecordAttendanceSummaryAsync("EMP-02", "2026-12", "26", "25", "2", "1", "0", "0", 0, default);
            Co(4);
            var attApp = await svc.ApproveAttendanceAsync(attOk.Id, attOk.Version, default);
            Assert(attApp.Status == "approved", "Clean attendance summary approved independently.");

            // 6. Payroll 3P (F3P): Group A Production, Group B Sales Commission (P&L closed guard), Group C Indirect (clamp 40..120%)
            Co(3);
            var f3a = await svc.CalculateF3PSheetAsync("F3P-A1", "2026-12", "EMP-01", "production_a", "8000000", "2000000", "0.5", "0.2", "0.2", "5000000", true, default);
            Assert(f3a.P3PerformanceSalary == "4500000" && f3a.Total3PSalary == "14500000", "F3P Group A factor=0.9 * 5M = 4.5M.");
            await RejectAsync(() => svc.CalculateF3PSheetAsync("F3P-B0", "2026-12", "EMP-02", "sales_b", "7000000", "1000000", "100000000", "100000000", "0.02", "0", false, default), "pay.f3p.pnl_not_closed");
            var f3b = await svc.CalculateF3PSheetAsync("F3P-B1", "2026-12", "EMP-02", "sales_b", "7000000", "1000000", "100000000", "100000000", "0.02", "0", true, default);
            Assert(f3b.P3PerformanceSalary == "2000000", "F3P Group B computes commission only on closed P&L.");
            var f3c = await svc.CalculateF3PSheetAsync("F3P-C1", "2026-12", "EMP-03", "indirect_c", "10000000", "2000000", "5000000", "150", "0", "0", true, default);
            Assert(f3c.P3PerformanceSalary == "6000000", "F3P Group C clamps 150% to 120% (5M * 1.2 = 6M).");
        }

        private sealed class ModStub : IVerpModulesStore
        {
            public Dictionary<Guid, PoAssignmentDto> Pos { get; } = [];
            public Dictionary<Guid, StockPackageDto> Pkgs { get; } = [];
            public Dictionary<Guid, ProductionHandoverDto> Hos { get; } = [];
            public Dictionary<Guid, InvoiceClearingDto> Clrs { get; } = [];
            public Dictionary<Guid, AttendanceSummaryDto> Atts { get; } = [];
            public Dictionary<Guid, Payroll3PSheetDto> F3ps { get; } = [];
            public Task<PagedResult<PoAssignmentDto>> ListPoAssignmentsAsync(PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<PoAssignmentDto>(Pos.Values.ToList(), null));
            public Task<PoAssignmentDto?> GetPoAssignmentAsync(Guid id, CancellationToken ct) => Task.FromResult(Pos.GetValueOrDefault(id));
            public Task InsertPoAssignmentAsync(PoAssignmentDto d, decimal qp, decimal df, decimal ofee, decimal tx, decimal tot, CancellationToken ct) { Pos[d.Id] = d; return Task.CompletedTask; }
            public Task UpdatePoAssignmentAsync(PoAssignmentDto d, CancellationToken ct) { Pos[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<PagedResult<StockPackageDto>> ListPackagesAsync(PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<StockPackageDto>(Pkgs.Values.ToList(), null));
            public Task<StockPackageDto?> GetPackageAsync(Guid id, CancellationToken ct) => Task.FromResult(Pkgs.GetValueOrDefault(id));
            public Task InsertPackageAsync(StockPackageDto d, decimal p, decimal s, Guid by, CancellationToken ct) { Pkgs[d.Id] = d; return Task.CompletedTask; }
            public Task UpdatePackageStatusAsync(Guid id, string st, long ver, CancellationToken ct) { Pkgs[id] = Pkgs[id] with { Status = st, Version = ver + 1 }; return Task.CompletedTask; }
            public Task<PagedResult<ProductionHandoverDto>> ListHandoversAsync(PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<ProductionHandoverDto>(Hos.Values.ToList(), null));
            public Task<ProductionHandoverDto?> GetHandoverAsync(Guid id, CancellationToken ct) => Task.FromResult(Hos.GetValueOrDefault(id));
            public Task InsertHandoverAsync(ProductionHandoverDto d, decimal q, CancellationToken ct) { Hos[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateHandoverAsync(ProductionHandoverDto d, decimal a, CancellationToken ct) { Hos[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<PagedResult<ProductCostCalcDto>> ListCostCalcsAsync(PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<ProductCostCalcDto>([], null));
            public Task<ProductCostCalcDto?> GetCostCalcAsync(Guid id, CancellationToken ct) => Task.FromResult<ProductCostCalcDto?>(null);
            public Task InsertCostCalcAsync(ProductCostCalcDto d, decimal o, decimal m, decimal lb, decimal ov, decimal t, decimal u, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateCostCalcAsync(ProductCostCalcDto d, CancellationToken ct) => Task.CompletedTask;
            public Task<PagedResult<InvoiceClearingDto>> ListClearingsAsync(PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<InvoiceClearingDto>(Clrs.Values.ToList(), null));
            public Task<InvoiceClearingDto?> GetClearingAsync(Guid id, CancellationToken ct) => Task.FromResult(Clrs.GetValueOrDefault(id));
            public Task InsertClearingAsync(InvoiceClearingDto d, decimal a, CancellationToken ct) { Clrs[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateClearingAsync(InvoiceClearingDto d, CancellationToken ct) { Clrs[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<PagedResult<AttendanceSummaryDto>> ListAttendanceAsync(string? ym, PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<AttendanceSummaryDto>(Atts.Values.ToList(), null));
            public Task<AttendanceSummaryDto?> GetAttendanceAsync(Guid id, CancellationToken ct) => Task.FromResult(Atts.GetValueOrDefault(id));
            public Task InsertAttendanceAsync(AttendanceSummaryDto d, decimal s, decimal a, decimal o, decimal pl, decimal ul, decimal sl, CancellationToken ct) { Atts[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateAttendanceAsync(AttendanceSummaryDto d, CancellationToken ct) { Atts[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<PagedResult<Payroll3PSheetDto>> ListF3PAsync(string? ym, PageRequest p, CancellationToken ct) => Task.FromResult(new PagedResult<Payroll3PSheetDto>(F3ps.Values.ToList(), null));
            public Task<Payroll3PSheetDto?> GetF3PAsync(Guid id, CancellationToken ct) => Task.FromResult(F3ps.GetValueOrDefault(id));
            public Task InsertF3PAsync(Payroll3PSheetDto d, decimal p1, decimal p2, decimal p3, decimal t, CancellationToken ct) { F3ps[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateF3PAsync(Payroll3PSheetDto d, CancellationToken ct) { F3ps[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
        }
    }
}
