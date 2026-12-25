using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Inventory.Contracts;
using Erp.Core.Modules.Purchasing.Application;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;
using Erp.Configuration.Checks;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Purchasing.Contracts;

// PUR-04 / IAM-04 / FIN-04: deferred service checks. Compile only during S1 coding (SEQ-01).
internal static partial class PurchasingPolicyChecks
{
    private static async Task CheckReceiptDocumentsAsync()
    {
        var scopes = new MutableScopeAccessor();
        scopes.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "receipt-document-check"));
        var store = new PurchasingStoreStub(); var effects = new DocumentReceiptEffects();
        var tx = new ReceiptDocumentTransaction(store, effects); var permissions = new StubPerms();
        var access = new ReceiptWarehouseAccess(); var ids = new UuidV7Generator(new StubClock());
        GoodsReceiptService Handler(IdempotencyContext? context = null) => new(tx, store, permissions, scopes, ids, new StubAudit(),
            new IdempotencyCompletion(context ?? new IdempotencyContext(), new StubNoIdem()), effects, effects, effects, effects, access);
        var date = new DateOnly(2026, 12, 3);
        var a = new PurchaseOrderLineDto(Id(701), 1, Id(20), "SAME", "First delivery", Id(201), "EA", 0, "10", "0", "100", "1000", date);
        var b = new PurchaseOrderLineDto(Id(702), 2, Id(20), "SAME", "Second delivery", Id(201), "EA", 0, "3", "0", "250", "750", date);
        var po = new PurchaseOrderDto(Id(700), "PO-DOC", Id(50), Id(20), "10", "0", "100", "1750", "0", "VND", date,
            1, "approved", Id(3), Id(4), 1)
        { Lines = [a, b] };
        store.Pos[po.Id] = po;
        ReceiptDocumentLineInput[] inputs = [new(a.Id, Id(202), "1", "box-v1"), new(b.Id, Id(201), "2", "base-v1")];
        var service = Handler();
        await RejectAsync(() => service.PreviewDocumentAsync(po.Id, Id(11), date, 1, inputs, default), PlatformErrors.NotFound("receipt warehouse").Code);
        var preview = await service.PreviewDocumentAsync(po.Id, Id(10), date, 1, inputs, default);
        Assert(preview.Lines.Count == 2 && preview.EstimatedAmount == "1500" && preview.Lines[0].BaseQuantity == "10" && preview.Lines[1].IsPartial,
            "Multi-line preview converts each source independently, sums currency amounts, and explains partial receipt.");
        Assert(store.ReceiptDocuments.Count == 0 && store.Grs.Count == 0 && effects.Stocks.Count == 0 && effects.Prepares == 0, "Preview cannot produce financial effects.");
        await RejectAsync(() => service.PostDocumentAsync("GR-DUP", po.Id, Id(10), date, 1, [inputs[0], inputs[0]], default), "pur.input.invalid");
        await RejectAsync(() => service.PostDocumentAsync("GR-OVER", po.Id, Id(10), date, 1,
            [inputs[0], inputs[1] with { Quantity = "4" }], default), "pur.receipt.over_tolerance");
        await RejectAsync(() => service.PostDocumentAsync("GR-STALE", po.Id, Id(10), date, 2, inputs, default), PlatformErrors.VersionMismatch().Code);
        effects.BlockMapping = true;
        await RejectAsync(() => service.PostDocumentAsync("GR-MAP", po.Id, Id(10), date, 1, inputs, default), "ACCOUNT_MAPPING_MISSING");
        effects.BlockMapping = false;
        store.ChangeUomOnLock = true;
        await RejectAsync(() => service.PostDocumentAsync("GR-UOM", po.Id, Id(10), date, 1, inputs, default), PlatformErrors.VersionMismatch().Code);
        store.ChangeUomOnLock = false;
        effects.FailStockAt = 2;
        await RejectAsync(() => service.PostDocumentAsync("GR-STOCK", po.Id, Id(10), date, 1, inputs, default), "pur.receipt.stock_resource_invalid");
        Assert(store.ReceiptDocuments.Count == 0 && store.Grs.Count == 0 && store.Pos[po.Id].Version == 1 && effects.Stocks.Count == 0 && effects.Events.Count == 0,
            "Failure on the second stock line rolls back the entire command's source and effect transaction.");
        effects.FailStockAt = null; effects.FailJournal = true;
        await RejectAsync(() => service.PostDocumentAsync("GR-JOURNAL", po.Id, Id(10), date, 1, inputs, default), "finance.check.rejected");
        Assert(store.Grs.Count == 0 && store.ReceiptDocuments.Count == 0 && effects.Stocks.Count == 0 && effects.Events.Count == 0,
            "Journal failure cannot commit earlier stock or receipt lines.");
        effects.FailJournal = false;
        var runs = tx.Executions;
        var document = await service.PostDocumentAsync("GR-DOCUMENT", po.Id, Id(10), date, 1, inputs, default);
        Assert(tx.Executions == runs + 1 && document.Lines.Count == 2 && document.Status == "posted" && document.JournalId.HasValue,
            "One receipt command uses one transaction and returns one posted header with stable child IDs.");
        Assert(document.TotalAmount == "1500" && document.FunctionalAmount == "1500" && effects.Journals.Single().Lines.Count == 4
            && effects.Journals[0].Lines.Sum(l => l.Debit) == 1500m && effects.Journals[0].Lines.Sum(l => l.Credit) == 1500m,
            "A multi-line receipt produces one balanced GRNI journal for all lines.");
        Assert(effects.Stocks.Count == 2 && effects.Stocks[0].FunctionalValue == 1000m && effects.Stocks[1].FunctionalValue == 500m
            && document.Lines[0].PoLineId == a.Id && document.Lines[1].PoLineId == b.Id
            && store.Pos[po.Id].Lines[0].ReceivedQty == "10" && store.Pos[po.Id].Lines[1].ReceivedQty == "2"
            && store.Pos[po.Id].Status == "partially_received", "Repeated items cannot merge their source quantities or prices.");
        var context = new IdempotencyContext();
        context.SetReplay(new("pur.gr.document.post", "same-key", "same-hash"), new(201, "pur.receipt_document", document.Id, 1, document.ReceiptNo, null, null, null));
        store.InactiveWarehouses.Add(Id(10)); // Retired masters must not turn replay into a new posting or conceal an authorized historic outcome.
        store.Pos[po.Id] = store.Pos[po.Id] with { Status = "received" }; // Replay must not revalidate a now-consumed PO or execute effects.
        var prepares = effects.Prepares;
        var replayed = await Handler(context).PostDocumentAsync("GR-DOCUMENT", po.Id, Id(10), date, 1, inputs, default);
        Assert(replayed.Id == document.Id && replayed.Lines.Select(l => l.Id).SequenceEqual(document.Lines.Select(l => l.Id))
            && effects.Prepares == prepares && effects.Stocks.Count == 2 && effects.Journals.Count == 1, "Replay returns the existing projection without writing again.");
        access.Allowed = new HashSet<Guid>();
        await RejectAsync(() => Handler(context).PostDocumentAsync("GR-DOCUMENT", po.Id, Id(10), date, 1, inputs, default), PlatformErrors.Forbidden("warehouse").Code);
        Assert((await service.ListDocumentsAsync(100, default)).Count == 0 && (await service.ListAsync(100, default)).Count == 0,
            "ABAC filters both document and legacy receipt listings before paging.");
        access.Allowed = null;
        permissions.Denied.Add("pur.receipt.post");
        await RejectAsync(() => Handler(context).PostDocumentAsync("GR-DOCUMENT", po.Id, Id(10), date, 1, inputs, default), PlatformErrors.Forbidden("pur.receipt.post").Code);
        permissions.Denied.Clear();
        var legacy = document.Lines[0] with
        {
            Id = Id(703),
            ReceiptNo = "GR-LEGACY",
            ReceiptDocumentId = null,
            DocumentLineNo = null,
            FunctionalAmount = null,
            InventoryAccountId = null,
            GrniAccountId = null,
            AccountPolicyVersion = null
        };
        store.Grs[legacy.Id] = legacy;
        var legacyContext = new IdempotencyContext();
        legacyContext.SetReplay(new("pur.gr.post", "legacy-key", "legacy-hash"), new(201, "pur.receipt", legacy.Id, 1, null, null, null, null));
        Assert((await Handler(legacyContext).PostAsync(legacy.ReceiptNo, po.Id, Id(10), "10", date, default)).Id == legacy.Id
            && effects.Prepares == prepares, "The compatible single-line receipt path must replay without new posting effects too.");
    }

    private sealed class ReceiptDocumentTransaction(PurchasingStoreStub store, DocumentReceiptEffects effects) : ITransactionRunner
    {
        public Guid CurrentTransactionId => Id(710);
        public int Executions { get; private set; }
        public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);
        public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct)
        {
            Executions++;
            var orders = store.Pos.ToArray(); var receipts = store.Grs.ToArray(); var documents = store.ReceiptDocuments.ToArray();
            var stockCount = effects.Stocks.Count; var eventCount = effects.Events.Count; var journalCount = effects.Journals.Count;
            try { return await work(ct); }
            catch
            {
                Restore(store.Pos, orders); Restore(store.Grs, receipts); Restore(store.ReceiptDocuments, documents);
                effects.Stocks.RemoveRange(stockCount, effects.Stocks.Count - stockCount);
                effects.Events.RemoveRange(eventCount, effects.Events.Count - eventCount);
                effects.Journals.RemoveRange(journalCount, effects.Journals.Count - journalCount);
                throw;
            }
        }
        private static void Restore<T>(Dictionary<Guid, T> target, KeyValuePair<Guid, T>[] snapshot)
        { target.Clear(); foreach (var entry in snapshot) target.Add(entry.Key, entry.Value); }
    }

    private sealed class DocumentReceiptEffects : IReceiptAccounting, IInventoryReceiptPort, IPostingService, IOutboxWriter
    {
        public List<InventoryReceiptRequest> Stocks { get; } = [];
        public List<IntegrationEvent> Events { get; } = [];
        public List<PostingRequest> Journals { get; } = [];
        public bool BlockMapping { get; set; }
        public bool FailJournal { get; set; }
        public int? FailStockAt { get; set; }
        public int Prepares { get; private set; }
        private int _stockStart; private int _eventStart;
        public Task<ReceiptAccountingPlan> PrepareAsync(Guid item, DateOnly date, string currency, decimal qty, decimal price, CancellationToken ct)
            => Task.FromResult(Plan(currency, qty, price));
        public Task<IReadOnlyList<ReceiptAccountingPlan>> PrepareBatchAsync(IReadOnlyList<ReceiptAccountingInput> inputs, DateOnly date, string currency, CancellationToken ct)
        {
            Prepares++; _stockStart = Stocks.Count; _eventStart = Events.Count;
            if (BlockMapping) throw new ErpException(new ErpError("ACCOUNT_MAPPING_MISSING", ErrorKind.Conflict, "Deferred mapping rejection."));
            return Task.FromResult<IReadOnlyList<ReceiptAccountingPlan>>(inputs.Select(l => Plan(currency, l.Quantity, l.UnitPrice)).ToArray());
        }
        private static ReceiptAccountingPlan Plan(string currency, decimal qty, decimal price)
            => new(Id(91), currency, 0, PurchasingMath.ComputeAmount(qty, price, 0), PurchasingMath.ComputeAmount(qty, price, 0), price,
                currency, 1m, "per_unit_of_from", null, null, Id(92), Id(93), "synthetic/PM-021");
        public Task<StockMovementDto> ReceiveAsync(InventoryReceiptRequest request, CancellationToken ct)
        {
            if (Stocks.Count - _stockStart + 1 == FailStockAt) throw new ErpException(new ErpError("pur.receipt.stock_resource_invalid", ErrorKind.Conflict, "Deferred stock rejection."));
            Stocks.Add(request);
            return Task.FromResult(new StockMovementDto(request.ReceiptId, request.PostingDate, Stocks.Count, request.WarehouseId, request.ItemId, "receipt", "in",
                DecimalText.Format(request.Quantity), DecimalText.Format(request.FunctionalUnitCost), DecimalText.Format(request.FunctionalValue), request.FunctionalCurrency,
                "purchasing.goods_receipt", request.ReceiptId, 1, null, null));
        }
        public Task<StockMovementDto> ReturnAsync(InventoryPurchaseReturnRequest request, CancellationToken ct)
            => throw new NotSupportedException("Not used in receipt document checks.");

        public Task<PeriodLock> LockPeriodAsync(Guid ledger, DateOnly date, CancellationToken ct) => Task.FromResult(new PeriodLock(ledger, Id(95), date, date, "open"));
        public Task<PostingResult> PostAsync(PostingRequest request, CancellationToken ct)
        {
            Assert(Stocks.Count - _stockStart == request.Lines.Count / 2 && Events.Count - _eventStart == request.Lines.Count / 2 + 1,
                "All stock lines and source events precede the only journal numbering operation.");
            if (FailJournal) throw new ErpException(new ErpError("finance.check.rejected", ErrorKind.Conflict, "Deferred journal rejection."));
            Journals.Add(request); return Task.FromResult(new PostingResult(Id(96), "GRNI-DOCUMENT", false));
        }
        public Task<Guid> AppendAsync(IntegrationEvent message, CancellationToken ct) { Events.Add(message); return Task.FromResult(Id(97)); }
    }
}
