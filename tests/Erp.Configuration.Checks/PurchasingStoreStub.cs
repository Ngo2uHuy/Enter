using Erp.Core.Modules.Purchasing.Application;
using Erp.Core.Modules.Purchasing.Contracts;
using Erp.Configuration.Checks;

namespace Erp.Core.Modules.Purchasing.Contracts;

internal sealed class PurchasingStoreStub : IPurchasingStore
{
    public Task<GoodsReceiptDto?> LockReceiptAsync(Guid id, CancellationToken ct) => GetReceiptAsync(id, ct);
    public Task<decimal> GetOtherAllocatedQuantityAsync(Guid invoiceId, Guid? invoiceLineId, Guid poId, Guid? poLineId, Guid? receiptId, CancellationToken ct)
        => Task.FromResult(Mats.Values.Where(m => m.IsCurrent && m.PoId == poId && m.PoLineId == poLineId && (!receiptId.HasValue || m.ReceiptId == receiptId) && !(m.SupplierInvoiceId == invoiceId && m.InvoiceLineId == invoiceLineId)).Sum(m => decimal.Parse(m.InvoiceQty, System.Globalization.CultureInfo.InvariantCulture)));
    public Dictionary<Guid, PurchaseRequisitionDto> Reqs { get; } = [];
    public Dictionary<Guid, PurchaseOrderDto> Pos { get; } = [];
    public Dictionary<Guid, GoodsReceiptDto> Grs { get; } = [];
    public Dictionary<Guid, InvoiceMatchDto> Mats { get; } = [];
    public Dictionary<Guid, PurchaseReturnDto> Rets { get; } = [];
    public Dictionary<Guid, SupplierInvoiceMatchSource> Invoices { get; } = [];
    public Dictionary<Guid, ReceiptDocumentDto> ReceiptDocuments { get; } = [];
    public HashSet<Guid> InactiveWarehouses { get; } = [];
    public Task<bool> IsActiveReceiptWarehouseAsync(Guid warehouseId, CancellationToken ct)
        => Task.FromResult(warehouseId == PolicyCheckHelpers.Id(10) && !InactiveWarehouses.Contains(warehouseId));
    public bool ChangeUomOnLock { get; set; }
    public IReadOnlyList<ReceiptUomOption> ReceiptUoms { get; set; } =
    [
        new(PolicyCheckHelpers.Id(201), "EA", PolicyCheckHelpers.Id(201), "EA", "1", 0, 0, "base-v1"),
        new(PolicyCheckHelpers.Id(202), "BOX", PolicyCheckHelpers.Id(201), "EA", "10", 0, 0, "box-v1")
    ];

    public Task<IReadOnlyList<PurchaseRequisitionDto>> ListRequisitionsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PurchaseRequisitionDto>>(Reqs.Values.ToList());
    public Task<PurchaseRequisitionDto?> GetRequisitionAsync(Guid id, CancellationToken ct) => Task.FromResult(Reqs.GetValueOrDefault(id));
    public Task InsertRequisitionAsync(PurchaseRequisitionDto r, decimal q, decimal e, CancellationToken ct) { Reqs[r.Id] = r; return Task.CompletedTask; }
    public Task UpdateRequisitionAsync(PurchaseRequisitionDto r, CancellationToken ct) { Reqs[r.Id] = r with { Version = r.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<PurchaseOrderDto>> ListOrdersAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PurchaseOrderDto>>(Pos.Values.ToList());
    public Task<PurchaseOrderDto?> GetOrderAsync(Guid id, CancellationToken ct) => Task.FromResult(Pos.GetValueOrDefault(id));
    public Task<PurchaseOrderDto?> LockOrderAsync(Guid id, CancellationToken ct) => GetOrderAsync(id, ct);
    public Task<bool> IsActiveSupplierAsync(Guid supplierId, CancellationToken ct) => Task.FromResult(supplierId != Guid.Empty);
    public Task<bool> HasLegacyOrderReferencesAsync(Guid poId, CancellationToken ct)
        => Task.FromResult(Grs.Values.Any(r => r.PoId == poId) || Mats.Values.Any(m => m.PoId == poId));
    public Task<SupplierInvoiceMatchSource?> GetSupplierInvoiceMatchSourceAsync(Guid invoiceId, CancellationToken ct)
        => Task.FromResult(Invoices.GetValueOrDefault(invoiceId));
    public Task<PurchaseOrderLinePolicy?> GetOrderLinePolicyAsync(Guid itemId, string currency, CancellationToken ct)
        => Task.FromResult<PurchaseOrderLinePolicy?>(new(PolicyCheckHelpers.Id(201), "EA", 0, $"SKU-{itemId}", "Receipt check item", currency == "USD" ? 2 : 0));
    public Task SaveOrderLinesAsync(Guid poId, IReadOnlyList<PurchaseOrderLineDto> lines, CancellationToken ct)
    { Pos[poId] = Pos[poId] with { Lines = lines }; return Task.CompletedTask; }
    public Task UpdateReceivedLineAsync(Guid poId, Guid lineId, decimal receivedQty, CancellationToken ct)
    { Pos[poId] = Pos[poId] with { Lines = Pos[poId].Lines.Select(l => l.Id == lineId ? l with { ReceivedQty = Erp.BuildingBlocks.Numerics.DecimalText.Format(receivedQty), Referenced = true } : l).ToArray() }; return Task.CompletedTask; }
    public Task<IReadOnlyList<PurchaseOrderDto>> ListReceivableOrdersAsync(string search, int limit, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<PurchaseOrderDto>>(Pos.Values.Where(p => p.PoNo.Contains(search, StringComparison.OrdinalIgnoreCase)
            && p.Status is "approved" or "partially_received").Take(limit).ToArray());
    public Task<ReceiptOptionsDto?> GetReceiptOptionsAsync(Guid poId, bool lockPolicy, CancellationToken ct, Guid? poLineId = null)
        => Task.FromResult<ReceiptOptionsDto?>(Pos.TryGetValue(poId, out var po)
            ? new(po, "ITEM", "Receipt check item", 0, lockPolicy && ChangeUomOnLock
                ? ReceiptUoms.Select(u => u with { PolicyVersion = "changed" }).ToArray() : ReceiptUoms)
            { Line = PurchasingMath.ResolveOrderLine(po, poLineId) } : null);
    public Task InsertOrderAsync(PurchaseOrderDto o, decimal q, decimal p, decimal t, decimal tol, CancellationToken ct) { Pos[o.Id] = o; return Task.CompletedTask; }
    public Task UpdateOrderAsync(PurchaseOrderDto o, decimal q, decimal rq, decimal p, decimal t, CancellationToken ct) { Pos[o.Id] = o with { Version = o.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<GoodsReceiptDto>> ListReceiptsAsync(int l, CancellationToken ct, IReadOnlySet<Guid>? warehouseIds = null, bool standalone = false)
        => Task.FromResult<IReadOnlyList<GoodsReceiptDto>>(Grs.Values.Where(r => (warehouseIds is null || warehouseIds.Contains(r.WarehouseId)) && (!standalone || r.ReceiptDocumentId is null)).Take(l).ToArray());
    public async Task<IReadOnlyList<ReceiptOptionsDto>> GetReceiptOptionsBatchAsync(Guid poId, IReadOnlyList<Guid?> lineIds, bool lockPolicy, CancellationToken ct, bool skipUnavailable = false)
    {
        var result = new List<ReceiptOptionsDto>();
        foreach (var id in lineIds) if (await GetReceiptOptionsAsync(poId, lockPolicy, ct, id) is { } option) result.Add(option);
        return result;
    }
    public Task<GoodsReceiptDto?> GetReceiptAsync(Guid id, CancellationToken ct) => Task.FromResult(Grs.GetValueOrDefault(id));
    public Task InsertReceiptAsync(GoodsReceiptDto r, decimal q, decimal u, CancellationToken ct) { Grs[r.Id] = r; return Task.CompletedTask; }
    public Task UpdateReceiptAsync(GoodsReceiptDto r, decimal rq, CancellationToken ct) { Grs[r.Id] = r with { Version = r.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<InvoiceMatchDto>> ListMatchesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvoiceMatchDto>>(Mats.Values.ToList());
    public async Task<IReadOnlyList<ReceiptDocumentDto>> ListReceiptDocumentsAsync(int limit, IReadOnlySet<Guid>? warehouses, CancellationToken ct)
    {
        var result = new List<ReceiptDocumentDto>();
        foreach (var d in ReceiptDocuments.Values.Where(d => warehouses is null || warehouses.Contains(d.WarehouseId)).Take(limit))
            result.Add((await GetReceiptDocumentAsync(d.Id, ct))!);
        return result;
    }
    public Task<ReceiptDocumentDto?> GetReceiptDocumentAsync(Guid id, CancellationToken ct)
        => Task.FromResult(ReceiptDocuments.TryGetValue(id, out var doc) ? doc with { Lines = Grs.Values.Where(r => r.ReceiptDocumentId == id).OrderBy(r => r.DocumentLineNo).ToArray() } : null);
    public Task InsertReceiptDocumentAsync(ReceiptDocumentDto document, CancellationToken ct)
    { ReceiptDocuments.Add(document.Id, document with { Lines = [] }); return Task.CompletedTask; }
    public Task SealReceiptDocumentAsync(Guid id, Guid journalId, Guid actor, CancellationToken ct)
    { ReceiptDocuments[id] = ReceiptDocuments[id] with { Status = "posted", PostedBy = actor, JournalId = journalId }; return Task.CompletedTask; }
    public Task<InvoiceMatchDto?> GetMatchAsync(Guid id, CancellationToken ct) => Task.FromResult(Mats.GetValueOrDefault(id));
    public Task InsertMatchAsync(InvoiceMatchDto m, decimal pa, decimal rq, decimal iq, decimal ia, decimal qv, decimal pv, CancellationToken ct) { Mats[m.Id] = m; return Task.CompletedTask; }
    public Task UpdateMatchAsync(InvoiceMatchDto m, CancellationToken ct) { Mats[m.Id] = m with { Version = m.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<PurchaseReturnDto>> ListReturnsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PurchaseReturnDto>>(Rets.Values.ToList());
    public Task<PurchaseReturnDto?> GetReturnAsync(Guid id, CancellationToken ct) => Task.FromResult(Rets.GetValueOrDefault(id));
    public Task InsertReturnAsync(PurchaseReturnDto r, decimal q, CancellationToken ct) { Rets[r.Id] = r; return Task.CompletedTask; }
    public Task UpdateReturnAsync(PurchaseReturnDto r, CancellationToken ct) { Rets[r.Id] = r with { Version = r.Version + 1 }; return Task.CompletedTask; }
}
