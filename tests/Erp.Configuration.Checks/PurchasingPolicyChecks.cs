using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Purchasing.Application;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Platform.Outbox;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Purchasing.Contracts;

/// <summary>Deferred PUR-01/03..06 (SOD-09, tolerance, 3-way match/hold) policy checks; chỉ compile trong coding (SEQ-01).</summary>
[Capability("PUR-01")]
[Capability("PUR-03")]
[Capability("PUR-04")]
[Capability("PUR-05")]
[Capability("PUR-06")]
internal static partial class PurchasingPolicyChecks
{
    public static async Task RunAsync()
    {
        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "pur-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new PurchasingStoreStub();
        var reqSvc = new PurchaseRequisitionService(tx, st, perm, acc, ids, aud, idem);
        var poSvc = new PurchaseOrderService(tx, st, perm, acc, ids, aud, idem);
        var receiptEffects = new ReceiptEffects();
        var grSvc = new GoodsReceiptService(tx, st, perm, acc, ids, aud, idem,
            receiptEffects, receiptEffects, receiptEffects, receiptEffects, new ReceiptWarehouseAccess());
        var matSvc = new PurchaseInvoiceMatchService(tx, st, perm, acc, ids, aud, idem);
        var retSvc = new PurchaseReturnService(tx, st, perm, acc, ids, aud, idem, receiptEffects, receiptEffects, receiptEffects, new ReceiptWarehouseAccess());

        // PUR-01: requisition SoD
        var req = await reqSvc.CreateAsync("PR-01", "CC-OPS", Id(20), "10", "1000000", "VND", "Restock", default);
        await RejectAsync(() => reqSvc.ApproveAsync(req.Id, req.Version, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "pur-check"));
        Assert((await reqSvc.ApproveAsync(req.Id, req.Version, default)).Status == "approved", "PR approved independently.");

        // PUR-03: PO SoD & amendment resets approval
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "pur-check"));
        var po = await poSvc.CreateAsync("PO-01", Id(50), Id(20), "10", "100000", "0.05", "VND", new(2026, 12, 1), default);
        await RejectAsync(() => poSvc.ApproveAsync(po.Id, po.Version, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "pur-check"));
        var poApp = await poSvc.ApproveAsync(po.Id, po.Version, default);
        var poAm = await poSvc.AmendAsync(po.Id, poApp.Version, "10", "110000", default);
        Assert(poAm.RevisionNo == 2 && poAm.Status == "submitted" && poAm.ApprovedBy is null, "PO amendment resets approval.");
        poApp = await poSvc.ApproveAsync(po.Id, poAm.Version, default);

        // PUR-04: SOD-09 & tolerance guard
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "pur-check"));
        await RejectAsync(() => grSvc.PostAsync("GR-01", po.Id, Id(10), "10", new(2026, 12, 2), default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "pur-check"));
        var preview = await grSvc.PreviewAsync(po.Id, Id(202), "1", new(2026, 12, 2), poApp.Version, default);
        Assert(preview.BaseQuantity == "10" && preview.EstimatedAmount == "1100000" && !preview.IsPartial && !preview.ExceedsTolerance,
            "Receipt preview converts boxes to base units without posting stock or GRNI.");
        Assert(st.Grs.Count == 0 && receiptEffects.Stock is null && receiptEffects.Events.Count == 0, "Preview must be read-only.");
        perm.Denied.Add(PurchasingPermissions.OrderView.Value);
        await RejectAsync(() => grSvc.PreviewAsync(po.Id, Id(201), "1", new(2026, 12, 2), poApp.Version, default), PlatformErrors.Forbidden("pur.order.view").Code);
        perm.Denied.Clear();
        perm.Denied.Add(PurchasingPermissions.ReceiptPost.Value);
        await RejectAsync(() => grSvc.OptionsAsync(po.Id, default), PlatformErrors.Forbidden("pur.receipt.post").Code);
        await RejectAsync(() => grSvc.PostAsync("GR-DENIED", po.Id, Id(10), "1", new(2026, 12, 2), default), PlatformErrors.Forbidden("pur.receipt.post").Code);
        perm.Denied.Clear();
        acc.Set(ExecutionScope.ForTenant(new(Id(1)), new(Id(5)), "pur-check"));
        await RejectAsync(() => grSvc.OptionsAsync(po.Id, default), PlatformErrors.Forbidden("pur.company_scope").Code);
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "pur-check"));
        Assert((await grSvc.PreviewAsync(po.Id, Id(201), "4", new(2026, 12, 2), poApp.Version, default)).IsPartial,
            "Partial receipt preview leaves the PO open.");
        Assert((await grSvc.PreviewAsync(po.Id, Id(201), "11", new(2026, 12, 2), poApp.Version, default)).ExceedsTolerance,
            "Over-tolerance preview explains the block before posting.");
        await RejectAsync(() => grSvc.PreviewAsync(po.Id, Id(202), "0.5", new(2026, 12, 2), poApp.Version, default), "pur.input.invalid");
        await RejectAsync(() => grSvc.PreviewAsync(po.Id, Id(999), "1", new(2026, 12, 2), poApp.Version, default), "pur.input.invalid");
        await RejectAsync(() => grSvc.PreviewAsync(po.Id, Id(201), "1", new(2026, 11, 30), poApp.Version, default), "pur.input.invalid");
        await RejectAsync(() => grSvc.PostAsync("GR-STALE", po.Id, Id(10), "1", new(2026, 12, 2), default,
            Id(202), poApp.Version - 1, "box-v1"), PlatformErrors.VersionMismatch().Code);
        await RejectAsync(() => grSvc.PostAsync("GR-UOM-STALE", po.Id, Id(10), "1", new(2026, 12, 2), default,
            Id(202), poApp.Version, "box-v0"), PlatformErrors.VersionMismatch().Code);
        st.ChangeUomOnLock = true;
        await RejectAsync(() => grSvc.PostAsync("GR-UOM-RACE", po.Id, Id(10), "1", new(2026, 12, 2), default,
            Id(202), poApp.Version, "box-v1"), PlatformErrors.VersionMismatch().Code);
        st.ChangeUomOnLock = false;
        Assert(st.Grs.Count == 0 && receiptEffects.Stock is null, "A changed UOM policy cannot create receipt/stock side effects.");
        Assert(ReceiptQuantityMath.Convert(99999999999999999999.99999999m, 1m, 8, 8) == 99999999999999999999.99999999m,
            "Large exact conversion must retain all storage digits.");
        await RejectAsync(() => Task.FromResult(ReceiptQuantityMath.Convert(1m, 0.5m, 0, 0)), "pur.input.invalid");
        await RejectAsync(() => Task.FromResult(ReceiptQuantityMath.Convert(99999999999999999999m, 10m, 0, 0)), "pur.input.invalid");
        await RejectAsync(() => Task.FromResult(ReceiptQuantityMath.Convert(99999999999999999999.99999999m, 1.00000001m, 8, 8)), "pur.input.invalid");
        Assert(ReceiptQuantityMath.Maximum(1.00000001m, 0.5m) == 1.50000002m, "Tolerance uses exact half-up at storage scale.");
        await RejectAsync(() => grSvc.PostAsync("GR-BAD", po.Id, Id(10), "11", new(2026, 12, 2), default), "pur.receipt.over_tolerance");
        receiptEffects.BlockMapping = true;
        await RejectAsync(() => grSvc.PostAsync("GR-NO-MAPPING", po.Id, Id(10), "10", new(2026, 12, 2), default), "ACCOUNT_MAPPING_MISSING");
        Assert(st.Grs.Count == 0 && receiptEffects.Stock is null && receiptEffects.Journal is null,
            "Missing accounting policy cannot create a posted receipt or stock side effects.");
        receiptEffects.BlockMapping = false;
        var gr = await grSvc.PostAsync("GR-01", po.Id, Id(10), "1", new(2026, 12, 2), default, Id(202), poApp.Version, "box-v1");
        Assert(gr.Status == "posted", "GR posted within tolerance by distinct receiver.");
        Assert(gr.UomId == Id(202) && gr.BaseUomId == Id(201) && gr.ReceivedQuantity == "1" && gr.ConversionFactor == "10" && gr.Quantity == "10" && gr.UomPolicyVersion == "box-v1",
            "Posted receipt retains the actual UOM while stock/matching/returns remain in base units.");
        Assert(receiptEffects.Stock is { Quantity: 10m, FunctionalValue: 1100000m }
            && receiptEffects.Stock.ReceiptId == gr.Id && receiptEffects.Stock.WarehouseId == Id(10),
            "Receipt must produce stock in the selected warehouse, valued at the PO amount.");
        Assert(receiptEffects.Journal is { Source.SourceType: "purchasing.goods_receipt", Source.PostingPurpose: "grni" }
            && receiptEffects.Journal.Source.SourceId == gr.Id
            && receiptEffects.Journal.Lines.Sum(l => l.Debit) == 1100000m
            && receiptEffects.Journal.Lines.Sum(l => l.Credit) == 1100000m,
            "Receipt must post balanced inventory/GRNI and retain the receipt source key.");
        Assert(receiptEffects.Events.Single().AggregateId == gr.Id, "Receipt publishes its durable outbox event.");

        // PUR-05: 3-way match variance holds + independent exception approval (no GL posting)
        st.Invoices[Id(80)] = new(Id(50), "VND", "1300000", "approved");
        var held = await matSvc.MatchAsync(po.Id, gr.Id, Id(80), "three_way", "10", "1300000", default);
        Assert(held.Status == "held", "Price variance outside tolerance must hold.");
        await RejectAsync(() => matSvc.ApproveExceptionAsync(held.Id, held.Version, "Supplier freight", default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "pur-check"));
        Assert((await matSvc.ApproveExceptionAsync(held.Id, held.Version, "Supplier freight", default)).Status == "exception_approved", "Independent exception override.");

        // PUR-06: purchase return capped by receipt qty + SoD
        await RejectAsync(() => retSvc.CreateAsync("PRET-BAD", gr.Id, "12", "Defective", default), "pur.return.exceeds_receipt");
        var ret = await retSvc.CreateAsync("PRET-01", gr.Id, "2", "Defective", default);
        await RejectAsync(() => retSvc.ApproveAndPostAsync(ret.Id, ret.Version, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "pur-check"));
        Assert((await retSvc.ApproveAndPostAsync(ret.Id, ret.Version, default)).Status == "posted", "Purchase return posted independently.");
        await CheckSourceLinesAsync();
        await CheckReceiptDocumentsAsync();
    }

    private static async Task CheckSourceLinesAsync()
    {
        var scopes = new MutableScopeAccessor();
        void Actor(int id) => scopes.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(id)), "pur-lines-check"));
        Actor(3);
        var store = new PurchasingStoreStub(); var tx = new StubTx(); var perms = new StubPerms();
        var ids = new UuidV7Generator(new StubClock()); var audit = new StubAudit();
        var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var orders = new PurchaseOrderService(tx, store, perms, scopes, ids, audit, idem);
        var effects = new ReceiptEffects();
        var receipts = new GoodsReceiptService(tx, store, perms, scopes, ids, audit, idem, effects, effects, effects, effects, new ReceiptWarehouseAccess());
        var matching = new PurchaseInvoiceMatchService(tx, store, perms, scopes, ids, audit, idem);
        var date = new DateOnly(2026, 12, 1);
        var po = await orders.CreateAsync("PO-LINES", Id(50), Guid.Empty, "", "", "0", "VND", date, default,
            [new(Id(20), "10", "100", date.AddDays(1)), new(Id(20), "3", "250", date.AddDays(2))]);
        var a = po.Lines[0]; var b = po.Lines[1];
        Assert(po.Lines.Count == 2 && a.Id != b.Id && a.ItemId == b.ItemId && po.TotalAmount == "1750" && po.Quantity == "10",
            "Repeated items retain separate source IDs/prices/dates; header quantity mirrors first line, not mixed totals.");
        await RejectAsync(() => orders.AmendLinesAsync(po.Id, po.Version,
            [new(a.ItemId, "10", "100", a.DeliveryDate, a.Id), new(a.ItemId, "3", "250", b.DeliveryDate, a.Id)], default), "pur.input.invalid");
        await RejectAsync(() => orders.CreateAsync("PO-TOO-MANY", Id(50), Id(20), "1", "1", "0", "VND", date, default,
            Enumerable.Repeat(new PurchaseOrderLineInput(Id(20), "1", "1", date), 101).ToArray()), "pur.input.invalid");
        await RejectAsync(() => orders.CreateAsync("PO-FRACTION", Id(50), Id(20), "1.5", "1", "0", "VND", date, default), "pur.input.invalid");
        Actor(4); po = await orders.ApproveAsync(po.Id, po.Version, default);
        Actor(5);
        await RejectAsync(() => receipts.OptionsAsync(po.Id, default), "pur.input.invalid");
        await RejectAsync(() => receipts.OptionsAsync(po.Id, default, Id(999)), PlatformErrors.NotFound("purchase order line").Code);
        var preview = await receipts.PreviewAsync(po.Id, Id(201), "2", date.AddDays(3), po.Version, default, b.Id);
        Assert(preview.PoLineId == b.Id && preview.EstimatedAmount == "500" && preview.RemainingQuantity == "3" && preview.IsPartial,
            "Receipt preview uses the chosen line, not the first item occurrence.");
        var receipt = await receipts.PostAsync("GR-LINE-B", po.Id, Id(10), "2", date.AddDays(3), default, Id(201), po.Version, "base-v1", b.Id);
        po = store.Pos[po.Id];
        Assert(receipt.PoLineId == b.Id && effects.Stock is { Quantity: 2m, FunctionalValue: 500m }
            && po.Lines[0].ReceivedQty == "0" && po.Lines[1].ReceivedQty == "2" && po.Status == "partially_received",
            "Receipt advances only its selected source line and posts its own value.");
        store.Invoices[Id(81)] = new(Id(50), "VND", "500", "approved");
        store.Invoices[Id(82)] = new(Id(50), "VND", "200", "approved");
        store.Invoices[Id(83)] = new(Id(50), "VND", "500", "approved");
        store.Invoices[Id(84)] = new(Id(50), "VND", "500", "approved");
        var match = await matching.MatchAsync(po.Id, receipt.Id, Id(81), "three_way", "2", "500", default);
        Assert(match.PoLineId == b.Id && match.PoAmount == "750" && match.Status == "matched" && match.PriceVariance == "0",
            "Three-way matching follows the receipt source line and its unit price.");
        await RejectAsync(() => matching.MatchAsync(po.Id, receipt.Id, Id(82), "three_way", "2", "200", default, a.Id), "pur.input.invalid");
        await RejectAsync(() => matching.MatchAsync(po.Id, null, Id(83), "two_way", "2", "500", default), "pur.input.invalid");
        await RejectAsync(() => matching.MatchAsync(po.Id, receipt.Id, Id(81), "three_way", "2", "200", default, b.Id), "pur.input.invalid");
        await RejectAsync(() => matching.MatchAsync(po.Id, receipt.Id, Id(999), "three_way", "2", "500", default, b.Id), PlatformErrors.NotFound("supplier invoice").Code);
        store.Invoices[Id(86)] = new(Id(51), "VND", "500", "approved");
        await RejectAsync(() => matching.MatchAsync(po.Id, receipt.Id, Id(86), "three_way", "2", "500", default, b.Id), "pur.input.invalid");
        store.Invoices[Id(87)] = new(Id(50), "USD", "500", "approved");
        await RejectAsync(() => matching.MatchAsync(po.Id, receipt.Id, Id(87), "three_way", "2", "500", default, b.Id), "pur.input.invalid");
        perms.Denied.Add("ap.invoice.view");
        await RejectAsync(() => matching.MatchAsync(po.Id, receipt.Id, Id(81), "three_way", "2", "500", default, b.Id), PlatformErrors.Forbidden("ap.invoice.view").Code);
        perms.Denied.Clear();
        store.Pos[Id(500)] = po with { Id = Id(500) };
        await RejectAsync(() => matching.MatchAsync(Id(500), receipt.Id, Id(84), "three_way", "2", "500", default, b.Id), "pur.input.invalid");
        await RejectAsync(() => orders.AmendLinesAsync(po.Id, po.Version,
            [new(a.ItemId, a.Quantity, a.UnitPrice, a.DeliveryDate, a.Id)], default), "pur.input.invalid");
        await RejectAsync(() => orders.AmendLinesAsync(po.Id, po.Version,
            [new(a.ItemId, a.Quantity, a.UnitPrice, a.DeliveryDate, a.Id), new(b.ItemId, b.Quantity, "1", b.DeliveryDate, b.Id)], default), "pur.input.invalid");
        await RejectAsync(() => orders.AmendLinesAsync(po.Id, po.Version,
            [new(a.ItemId, a.Quantity, a.UnitPrice, a.DeliveryDate, a.Id), new(b.ItemId, "1", b.UnitPrice, b.DeliveryDate, b.Id)], default), "pur.order.below_received");
        _ = await receipts.PostAsync("GR-LINE-A", po.Id, Id(10), "10", date.AddDays(3), default, Id(201), po.Version, "base-v1", a.Id);
        po = store.Pos[po.Id];
        Assert(po.Status == "partially_received", "Fulfilling one repeated-item line cannot complete another line.");
        _ = await receipts.PostAsync("GR-LINE-B-END", po.Id, Id(10), "1", date.AddDays(3), default, Id(201), po.Version, "base-v1", b.Id);
        po = store.Pos[po.Id];
        Assert(po.Status == "received" && po.Lines[0].ReceivedQty == "10" && po.Lines[1].ReceivedQty == "3" && po.ReceivedQty == "10",
            "PO completes only when every line is received, without mixing header UOM quantities.");
        Actor(3);
        var usd = await orders.CreateAsync("PO-USD", Id(50), Id(20), "3", "0.15", "0", "USD", date, default);
        Assert(usd.TotalAmount == "0.45" && usd.Lines[0].MinorUnit == 2, "PO line money follows the source currency minor unit.");
        Actor(4); usd = await orders.ApproveAsync(usd.Id, usd.Version, default);
        store.Invoices[Id(85)] = new(Id(50), "USD", "0.45", "approved");
        var usdMatch = await matching.MatchAsync(usd.Id, null, Id(85), "two_way", "3", "0.45", default, usd.Lines[0].Id);
        Assert(usdMatch.Status == "matched" && usdMatch.PriceVariance == "0", "Two-way matching must retain currency cents.");
        Assert(PurchasingMath.ComputeAmount(1.00000001m, 0.5m, 8) == 0.50000001m,
            "Amount multiplication must preserve a midpoint before half-up rounding.");
        Assert(PurchasingMath.ComputeAmount(99999999999999999999.99999999m, 0.00000001m, 0) == 1000000000000m,
            "Large valid intermediate amount must be rounded without decimal precision loss.");
    }

    private sealed class ReceiptEffects : IReceiptAccounting, IPurchaseReturnAccounting, IInventoryReceiptPort, IPostingService, IOutboxWriter
    {
        public bool BlockMapping { get; set; }
        public InventoryReceiptRequest? Stock { get; private set; }
        public InventoryPurchaseReturnRequest? ReturnStock { get; private set; }
        public PostingRequest? Journal { get; private set; }
        public List<IntegrationEvent> Events { get; } = [];
        private int _eventStart;
        public Task<ReceiptAccountingPlan> PrepareAsync(Guid item, DateOnly date, string currency, decimal quantity, decimal unitPrice, CancellationToken ct)
        {
            _eventStart = Events.Count;
            if (BlockMapping) throw new ErpException(new ErpError("ACCOUNT_MAPPING_MISSING", ErrorKind.Conflict, "Deferred missing policy case."));
            return Task.FromResult(new ReceiptAccountingPlan(Id(91), currency, 0, quantity * unitPrice, quantity * unitPrice,
                unitPrice, currency, 1m, "per_unit_of_from", null, null, Id(92), Id(93), "synthetic/PM-021"));
        }
        public async Task<IReadOnlyList<ReceiptAccountingPlan>> PrepareBatchAsync(IReadOnlyList<ReceiptAccountingInput> inputs, DateOnly date, string currency, CancellationToken ct)
        {
            var plans = new List<ReceiptAccountingPlan>();
            foreach (var input in inputs) plans.Add(await PrepareAsync(input.ItemId, date, currency, input.Quantity, input.UnitPrice, ct));
            return plans;
        }
        public Task<PurchaseReturnPostingPlan> PreparePurchaseReturnAsync(Guid receiptId, decimal returnQty, DateOnly postingDate, CancellationToken ct)
            => Task.FromResult(new PurchaseReturnPostingPlan(Id(91), "VND", 0, returnQty * 110000m, 110000m, "synthetic/PM-027",
                [new PostingLine(Id(93), [], returnQty * 110000m, 0m, "GRNI rev"), new PostingLine(Id(92), [], 0m, returnQty * 110000m, "Inv cr")]));
        public Task<StockMovementDto> ReceiveAsync(InventoryReceiptRequest request, CancellationToken ct)
        {
            Stock = request;
            return Task.FromResult(new StockMovementDto(Id(94), request.PostingDate, 1, request.WarehouseId, request.ItemId,
                "receipt", "in", "10", "110000", "1100000", request.FunctionalCurrency, "purchasing.goods_receipt", request.ReceiptId, 1, null, null));
        }
        public Task<StockMovementDto> ReturnAsync(InventoryPurchaseReturnRequest request, CancellationToken ct)
        {
            ReturnStock = request;
            return Task.FromResult(new StockMovementDto(Id(94), request.PostingDate, 2, request.WarehouseId, request.ItemId,
                "purchase_return", "out", "2", "110000", "220000", request.FunctionalCurrency, "purchasing.purchase_return", request.ReturnId, 1, null, null));
        }
        public Task<PeriodLock> LockPeriodAsync(Guid ledger, DateOnly date, CancellationToken ct) => Task.FromResult(new PeriodLock(ledger, Id(95), date, date, "open"));
        public Task<PostingResult> PostAsync(PostingRequest request, CancellationToken ct)
        {
            if (request.Source.SourceType == "purchasing.goods_receipt")
                Assert(Stock is not null && Stock.ReceiptId == request.Source.SourceId && Events.Count == _eventStart + 1, "Stock and source outbox precede final journal numbering.");
            Journal = request;
            return Task.FromResult(new PostingResult(Id(96), "GRNI-001", false));
        }
        public Task<Guid> AppendAsync(IntegrationEvent message, CancellationToken ct)
        {
            Events.Add(message);
            return Task.FromResult(Id(97));
        }
    }
}
