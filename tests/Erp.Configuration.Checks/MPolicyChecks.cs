using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.BudgetCostingHrm.Application;
using Erp.Core.Modules.BudgetCostingHrm.Contracts;
using Erp.Core.Modules.MidMarketExtensions.Application;
using Erp.Core.Modules.MidMarketExtensions.Contracts;
using Erp.Core.Modules.ProjectServiceRetail.Application;
using Erp.Core.Modules.ProjectServiceRetail.Contracts;
using Erp.Core.Modules.SupplyManufacturing.Application;
using Erp.Core.Modules.SupplyManufacturing.Contracts;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Configuration.Checks
{
    [Capability("FND-07"), Capability("WMS-01"), Capability("BUD-03"), Capability("PRJ-01"), Capability("RET-02")]
    internal static class MPolicyChecks
    {
        public static async Task RunAsync()
        {
            await MidMarketExtensionsPolicyChecks.RunAsync().ConfigureAwait(false);
            await SupplyManufacturingPolicyChecks.RunAsync().ConfigureAwait(false);
            await BudgetCostingHrmPolicyChecks.RunAsync().ConfigureAwait(false);
            await ProjectServiceRetailPolicyChecks.RunAsync().ConfigureAwait(false);
        }
    }
}

namespace Erp.Core.Modules.MidMarketExtensions.Contracts
{
    internal static class MidMarketExtensionsPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Co(int a) => acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(a)), "m-ext"));
            Co(3);
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var st = new ExtStub();
            var svc = new MidMarketExtensionsService(tx, st, perm, acc, ids, aud, idem);
            await RejectAsync(() => svc.CreateCustomFieldAsync("sales_order", "cf_1", "text", false, false, false, "SELECT * FROM users", default), "cfg.rule.unsafe_expression");
            var cf = await svc.CreateCustomFieldAsync("sales_order", "cf_1", "text", true, false, false, "amount > 0", default);
            Assert(cf.IsIndexed, "Safe allowlisted custom field accepted.");
            await RejectAsync(() => svc.CreateWebhookAsync("WH-1", "http://insecure.local", "inv.posted", "vault:wh1", 300, default), "ext.input.invalid");
            var ocr = await svc.CreateOcrDraftAsync(Id(50), "supplier_invoice", "1000000", "100000", "VND", "sha256:0123456789abcdef", default);
            Assert(ocr.Status == "draft_unverified", "DOC-05 OCR draft starts unverified.");
            var ver = await svc.VerifyOcrDraftAsync(ocr.Id, ocr.Version, default);
            Assert(ver.Status == "verified", "OCR draft verified by human.");
            var bc = await svc.CreateBlanketContractAsync("BC-01", "sales", Id(60), "VND", "1000000", new(2026, 1, 1), new(2026, 12, 31), default);
            await RejectAsync(() => svc.ReleaseBlanketContractAsync(bc.Id, bc.Version, "1200000", default), "comm.blanket.exceeds_commitment");
            var rel = await svc.ReleaseBlanketContractAsync(bc.Id, bc.Version, "400000", default);
            Assert(rel.ReleasedAmount == "400000", "Blanket release within commitment accepted.");
            var lot = await svc.RegisterLotSerialAsync(Id(70), "LOT-01", "lot", "supplier_consignment", "quarantine", "50000", null, default);
            Assert(!MidMarketExtensionsService.CanAllocateLotForIssue(lot) && !MidMarketExtensionsService.CountsInCompanyInventoryAsset(lot), "INV-09/10 quarantine blocks issue and consignment excluded from company assets.");
            await RejectAsync(() => svc.CreateCloseControlAsync("allocation_rule", "AL-1", "2026-12", "1000", "900", default), "fin.allocation.unbalanced");
            var cc = await svc.CreateCloseControlAsync("allocation_rule", "AL-1", "2026-12", "1000", "1000", default);
            await RejectAsync(() => svc.ApproveCloseControlAsync(cc.Id, cc.Version, default), "iam.sod.same_actor");
            Co(4);
            var cca = await svc.ApproveCloseControlAsync(cc.Id, cc.Version, default);
            Assert(cca.Status == "approved", "Independent approver approves close control.");
        }

        private sealed class ExtStub : IMidMarketExtensionsStore
        {
            public Dictionary<Guid, OcrDraftDto> Ocr { get; } = [];
            public Dictionary<Guid, BlanketContractDto> Bc { get; } = [];
            public Dictionary<Guid, CloseAllocationControlDto> Cc { get; } = [];
            public Task<IReadOnlyList<ConfigOverrideDto>> ListConfigOverridesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ConfigOverrideDto>>([]);
            public Task InsertConfigOverrideAsync(ConfigOverrideDto d, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<CustomFieldDefDto>> ListCustomFieldsAsync(string? e, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CustomFieldDefDto>>([]);
            public Task<int> CountIndexedFieldsAsync(string e, CancellationToken ct) => Task.FromResult(0);
            public Task InsertCustomFieldAsync(CustomFieldDefDto d, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<FeatureFlagDto>> ListFeatureFlagsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<FeatureFlagDto>>([]);
            public Task UpsertFeatureFlagAsync(FeatureFlagDto d, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<WebhookEndpointDto>> ListWebhooksAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<WebhookEndpointDto>>([]);
            public Task InsertWebhookAsync(WebhookEndpointDto d, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task<OcrDraftDto?> GetOcrDraftAsync(Guid id, CancellationToken ct) => Task.FromResult(Ocr.GetValueOrDefault(id));
            public Task InsertOcrDraftAsync(OcrDraftDto d, decimal a, decimal t, CancellationToken ct) { Ocr[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateOcrDraftAsync(OcrDraftDto d, CancellationToken ct) { Ocr[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<BlanketContractDto>> ListBlanketContractsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<BlanketContractDto>>(Bc.Values.ToList());
            public Task<BlanketContractDto?> GetBlanketContractAsync(Guid id, CancellationToken ct) => Task.FromResult(Bc.GetValueOrDefault(id));
            public Task InsertBlanketContractAsync(BlanketContractDto d, decimal c, CancellationToken ct) { Bc[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateBlanketContractAsync(BlanketContractDto d, decimal r, CancellationToken ct) { Bc[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<LotSerialControlDto>> ListLotsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<LotSerialControlDto>>([]);
            public Task<LotSerialControlDto?> GetLotAsync(Guid id, CancellationToken ct) => Task.FromResult<LotSerialControlDto?>(null);
            public Task InsertLotAsync(LotSerialControlDto d, decimal s, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<CloseAllocationControlDto>> ListCloseControlsAsync(string? ym, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CloseAllocationControlDto>>(Cc.Values.ToList());
            public Task<CloseAllocationControlDto?> GetCloseControlAsync(Guid id, CancellationToken ct) => Task.FromResult(Cc.GetValueOrDefault(id));
            public Task InsertCloseControlAsync(CloseAllocationControlDto d, decimal s, decimal a, CancellationToken ct) { Cc[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateCloseControlAsync(CloseAllocationControlDto d, decimal a, CancellationToken ct) { Cc[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
        }
    }
}

namespace Erp.Core.Modules.SupplyManufacturing.Contracts
{
    internal static class SupplyManufacturingPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Co(int a) => acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(a)), "m-mfg"));
            Co(3);
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var st = new MfgStub();
            var svc = new SupplyManufacturingService(tx, st, perm, acc, ids, aud, idem);
            var bin = await svc.CreateBinAsync(Id(10), "Z1", "B-01", "100", "standard", default);
            await RejectAsync(() => svc.PutawayToBinAsync(bin.Id, bin.Version, "50", "flammable", default), "wms.bin.incompatible_hazard");
            await RejectAsync(() => svc.PutawayToBinAsync(bin.Id, bin.Version, "120", "standard", default), "wms.bin.capacity_exceeded");
            var ship = await svc.CreateShipmentAsync("SH-01", "outbound", "GHTK", "50000", "VND", default);
            await RejectAsync(() => svc.UpdateShipmentTrackingAsync(ship.Id, ship.Version, "in_transit", 1, "50000", null, default), "scm.tracking.stale_callback");
            var sh2 = await svc.UpdateShipmentTrackingAsync(ship.Id, ship.Version, "delivered", 2, "52000", "POD-1", default);
            Assert(sh2.Status == "delivered" && sh2.StatusSeq == 2, "SCM-03 monotonic tracking accepted.");
            var insp = await svc.RecordInspectionAsync("QC-01", "incoming", "SPEC-V1", Id(20), "LOT-1", "12.5", "9.0", "11.0", default);
            Assert(insp.Disposition == "quarantine", "QMS-02 out-of-spec auto-quarantines.");
            await RejectAsync(() => svc.DispositionInspectionAsync(insp.Id, insp.Version, "released", default), "iam.sod.same_actor");
            Co(4);
            var disp = await svc.DispositionInspectionAsync(insp.Id, insp.Version, "rework", default);
            Assert(disp.Disposition == "rework", "QMS-03 independent disposition approved.");
        }

        private sealed class MfgStub : ISupplyManufacturingStore
        {
            public Dictionary<Guid, BinLocationDto> Bins { get; } = [];
            public Dictionary<Guid, ShipmentDto> Ships { get; } = [];
            public Dictionary<Guid, InspectionRecordDto> Insps { get; } = [];
            public Task<IReadOnlyList<BinLocationDto>> ListBinsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<BinLocationDto>>(Bins.Values.ToList());
            public Task<BinLocationDto?> GetBinAsync(Guid id, CancellationToken ct) => Task.FromResult(Bins.GetValueOrDefault(id));
            public Task InsertBinAsync(BinLocationDto d, decimal mx, decimal us, CancellationToken ct) { Bins[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateBinWeightAsync(Guid id, decimal us, long ver, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<WarehouseTaskDto>> ListTasksAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<WarehouseTaskDto>>([]);
            public Task<WarehouseTaskDto?> GetTaskAsync(Guid id, CancellationToken ct) => Task.FromResult<WarehouseTaskDto?>(null);
            public Task InsertTaskAsync(WarehouseTaskDto d, decimal p, decimal a, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateTaskAsync(WarehouseTaskDto d, decimal a, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<ShipmentDto>> ListShipmentsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ShipmentDto>>(Ships.Values.ToList());
            public Task<ShipmentDto?> GetShipmentAsync(Guid id, CancellationToken ct) => Task.FromResult(Ships.GetValueOrDefault(id));
            public Task InsertShipmentAsync(ShipmentDto d, decimal q, decimal a, Guid by, CancellationToken ct) { Ships[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateShipmentAsync(ShipmentDto d, decimal a, CancellationToken ct) { Ships[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<MrpProposalDto>> ListMrpProposalsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<MrpProposalDto>>([]);
            public Task<MrpProposalDto?> GetMrpProposalAsync(Guid id, CancellationToken ct) => Task.FromResult<MrpProposalDto?>(null);
            public Task InsertMrpProposalAsync(MrpProposalDto d, decimal g, decimal n, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateMrpProposalAsync(MrpProposalDto d, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<ProductionOrderDto>> ListProductionOrdersAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ProductionOrderDto>>([]);
            public Task<ProductionOrderDto?> GetProductionOrderAsync(Guid id, CancellationToken ct) => Task.FromResult<ProductionOrderDto?>(null);
            public Task InsertProductionOrderAsync(ProductionOrderDto d, decimal p, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateProductionOrderAsync(ProductionOrderDto d, decimal c, decimal s, decimal w, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<InspectionRecordDto>> ListInspectionsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<InspectionRecordDto>>(Insps.Values.ToList());
            public Task<InspectionRecordDto?> GetInspectionAsync(Guid id, CancellationToken ct) => Task.FromResult(Insps.GetValueOrDefault(id));
            public Task InsertInspectionAsync(InspectionRecordDto d, decimal m, decimal mn, decimal mx, CancellationToken ct) { Insps[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateInspectionAsync(InspectionRecordDto d, CancellationToken ct) { Insps[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<MaintenanceWorkOrderDto>> ListWorkOrdersAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<MaintenanceWorkOrderDto>>([]);
            public Task InsertWorkOrderAsync(MaintenanceWorkOrderDto d, decimal s, decimal l, Guid by, CancellationToken ct) => Task.CompletedTask;
        }
    }
}

namespace Erp.Core.Modules.BudgetCostingHrm.Contracts
{
    internal static class BudgetCostingHrmPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Co(int a) => acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(a)), "m-hrm"));
            Co(3);
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var st = new HrmStub();
            var svc = new BudgetCostingHrmService(tx, st, perm, acc, ids, aud, idem);
            var bud = await svc.CreateBudgetAsync("BUD-2026-IT", 2026, "CC-IT", "642", "hard_stop", false, "100000000", default);
            await RejectAsync(() => svc.ApproveBudgetAsync(bud.Id, bud.Version, default), "iam.sod.same_actor");
            Co(4);
            var budA = await svc.ApproveBudgetAsync(bud.Id, bud.Version, default);
            await RejectAsync(() => svc.CommitBudgetAsync(budA.Id, budA.Version, "120000000", default), "bud.hard_stop_exceeded");
            var sim = await svc.RecordCostEntryAsync("allocation_sim", "SIM-1", "2026-12", "500000", "550000", "10", true, default);
            Assert(sim.Status == "simulated" && sim.VarianceAmount == "50000", "CST-05/06 simulation does not post and computes variance.");
            Co(3);
            var run = await svc.CreatePayrollRunAsync("PR-2026-12", "2026-12", "100000000", "5000000", "10500000", "21500000", default);
            Assert(run.NetPayTotal == "84500000", "PAY-02/06 reconciles gross - pit - employee insurance.");
            await RejectAsync(() => svc.ApproveAndLockPayrollRunAsync(run.Id, run.Version, default), "iam.sod.same_actor");
            Co(4);
            var locked = await svc.ApproveAndLockPayrollRunAsync(run.Id, run.Version, default);
            Assert(locked.Status == "locked", "PAY-05 independent lock.");
        }

        private sealed class HrmStub : IBudgetCostingHrmStore
        {
            public Dictionary<Guid, BudgetEnvelopeDto> Buds { get; } = [];
            public Dictionary<Guid, PayrollRunDto> Runs { get; } = [];
            public Task<IReadOnlyList<BudgetEnvelopeDto>> ListBudgetsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<BudgetEnvelopeDto>>(Buds.Values.ToList());
            public Task<BudgetEnvelopeDto?> GetBudgetAsync(Guid id, CancellationToken ct) => Task.FromResult(Buds.GetValueOrDefault(id));
            public Task InsertBudgetAsync(BudgetEnvelopeDto d, decimal e, CancellationToken ct) { Buds[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateBudgetAsync(BudgetEnvelopeDto d, decimal c, decimal a, CancellationToken ct) { Buds[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<CostLedgerDto>> ListCostLedgerAsync(string? ym, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CostLedgerDto>>([]);
            public Task InsertCostLedgerAsync(CostLedgerDto d, decimal s, decimal a, decimal v, decimal dr, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<EmployeeDto>> ListEmployeesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<EmployeeDto>>([]);
            public Task<EmployeeDto?> GetEmployeeAsync(Guid id, CancellationToken ct) => Task.FromResult<EmployeeDto?>(null);
            public Task InsertEmployeeAsync(EmployeeDto d, decimal lb, decimal sal, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateEmployeeLeaveAsync(Guid id, decimal lb, long ver, CancellationToken ct) => Task.CompletedTask;
            public Task<LeaveTimesheetDto?> GetLeaveTimesheetAsync(Guid id, CancellationToken ct) => Task.FromResult<LeaveTimesheetDto?>(null);
            public Task InsertLeaveTimesheetAsync(LeaveTimesheetDto d, decimal q, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateLeaveTimesheetAsync(LeaveTimesheetDto d, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<PayrollRunDto>> ListPayrollRunsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PayrollRunDto>>(Runs.Values.ToList());
            public Task<PayrollRunDto?> GetPayrollRunAsync(Guid id, CancellationToken ct) => Task.FromResult(Runs.GetValueOrDefault(id));
            public Task InsertPayrollRunAsync(PayrollRunDto d, decimal g, decimal p, decimal ie, decimal ir, decimal n, CancellationToken ct) { Runs[d.Id] = d; return Task.CompletedTask; }
            public Task UpdatePayrollRunAsync(PayrollRunDto d, CancellationToken ct) { Runs[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
        }
    }
}

namespace Erp.Core.Modules.ProjectServiceRetail.Contracts
{
    internal static class ProjectServiceRetailPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Co(int a) => acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(a)), "m-ret"));
            Co(3);
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var st = new RetStub();
            var svc = new ProjectServiceRetailService(tx, st, perm, acc, ids, aud, idem);
            await RejectAsync(() => svc.CreateTicketAsync("TK-1", "EQ-1", "warranty", "p1", 60, "500000", default), "svc.warranty.non_zero_billable");
            var sh = await svc.OpenShiftAsync("ST-01", "REG-01", "SH-01", "1000000", default);
            await RejectAsync(() => svc.OpenShiftAsync("ST-01", "REG-01", "SH-02", "1000000", default), "ret.shift.already_open");
            await RejectAsync(() => svc.RecordPosSaleAsync(sh.Id, "POS-01", "off-1", "250000", "200000", default), "ret.sale.tender_mismatch");
            var sale = await svc.RecordPosSaleAsync(sh.Id, "POS-01", "off-1", "250000", "250000", default);
            var dedup = await svc.RecordPosSaleAsync(sh.Id, "POS-01-DUP", "off-1", "250000", "250000", default);
            Assert(dedup.Id == sale.Id, "RET-05 offline sync key deduplicates sale.");
            await RejectAsync(() => svc.RefundPosSaleAsync(sale.Id, sale.Version, "300000", default), "ret.refund.exceeds_remaining");
            await RejectAsync(() => svc.ReconcileShiftAsync(sh.Id, sh.Version, "1250000", default), "iam.sod.same_actor");
            Co(4);
            var rec = await svc.ReconcileShiftAsync(sh.Id, sh.Version, "1250000", default);
            Assert(rec.Status == "reconciled", "RET-04 independent drawer reconciliation.");
        }

        private sealed class RetStub : IProjectServiceRetailStore
        {
            public Dictionary<Guid, PosShiftDto> Shifts { get; } = [];
            public Dictionary<Guid, PosSaleDto> Sales { get; } = [];
            public Task<IReadOnlyList<ProjectHeaderDto>> ListProjectsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ProjectHeaderDto>>([]);
            public Task<ProjectHeaderDto?> GetProjectAsync(Guid id, CancellationToken ct) => Task.FromResult<ProjectHeaderDto?>(null);
            public Task InsertProjectAsync(ProjectHeaderDto d, decimal b, decimal r, CancellationToken ct) => Task.CompletedTask;
            public Task UpdateProjectAsync(ProjectHeaderDto d, decimal a, decimal b, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<ServiceTicketDto>> ListTicketsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ServiceTicketDto>>([]);
            public Task InsertTicketAsync(ServiceTicketDto d, decimal b, Guid by, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<PosShiftDto>> ListShiftsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PosShiftDto>>(Shifts.Values.ToList());
            public Task<bool> HasOpenShiftAsync(string sc, string rc, CancellationToken ct) => Task.FromResult(Shifts.Values.Any(x => x.StoreCode == sc && x.RegisterCode == rc && x.Status == "open"));
            public Task<PosShiftDto?> GetShiftAsync(Guid id, CancellationToken ct) => Task.FromResult(Shifts.GetValueOrDefault(id));
            public Task InsertShiftAsync(PosShiftDto d, decimal f, CancellationToken ct) { Shifts[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateShiftAsync(PosShiftDto d, decimal e, decimal? c, decimal v, CancellationToken ct) { Shifts[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
            public Task<PosSaleDto?> GetSaleAsync(Guid id, CancellationToken ct) => Task.FromResult(Sales.GetValueOrDefault(id));
            public Task<PosSaleDto?> FindSaleByOfflineKeyAsync(string k, CancellationToken ct) => Task.FromResult(Sales.Values.FirstOrDefault(x => x.OfflineSyncKey == k));
            public Task InsertSaleAsync(PosSaleDto d, decimal a, decimal t, Guid by, CancellationToken ct) { Sales[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateSaleRefundAsync(PosSaleDto d, decimal r, CancellationToken ct) { Sales[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
        }
    }
}
