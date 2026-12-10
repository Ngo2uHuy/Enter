using Erp.Core.Modules.Sales.Application;
using Erp.Core.Modules.Sales.Contracts;

namespace Erp.Core.Modules.Sales.Contracts;

internal sealed class SalesStoreStub : ISalesStore
{
    public HashSet<Guid> Customers { get; } = [];
    public List<SalesLinePolicy> LinePolicies { get; } = [];
    public Task<bool> IsActiveCustomerAsync(Guid id, CancellationToken ct) => Task.FromResult(Customers.Contains(id));
    public Task<SalesOrderDto?> LockOrderAsync(Guid id, CancellationToken ct) => GetOrderAsync(id, ct);
    public Task<SalesLinePolicy?> GetLinePolicyAsync(Guid itemId, Guid? uomId, Guid? priceId, string currency, DateOnly date, CancellationToken ct)
        => Task.FromResult(LinePolicies.FirstOrDefault(p => p.ItemId == itemId && (!uomId.HasValue ? p.UomId == p.BaseUomId : p.UomId == uomId)
            && (!priceId.HasValue || p.PriceListId == priceId) && Pls.TryGetValue(p.PriceListId, out var price) && price.Status == "active"
            && price.CurrencyCode == currency && price.EffectiveFrom <= date && (price.EffectiveTo is null || price.EffectiveTo >= date)));
    public Task SaveOrderLinesAsync(Guid id, IReadOnlyList<SalesOrderLineDto> lines, CancellationToken ct) { Sos[id] = Sos[id] with { Lines = lines }; return Task.CompletedTask; }
    public Task UpdateLineFulfillmentAsync(Guid id, Guid lineId, decimal delivered, decimal billed, CancellationToken ct)
    {
        Sos[id] = Sos[id] with { Lines = Sos[id].Lines.Select(l => l.Id == lineId ? l with { DeliveredQty = Erp.BuildingBlocks.Numerics.DecimalText.Format(delivered), BilledQty = Erp.BuildingBlocks.Numerics.DecimalText.Format(billed) } : l).ToArray() };
        return Task.CompletedTask;
    }
    public Task<decimal> GetDeliveryBilledQtyAsync(Guid id, CancellationToken ct) => Task.FromResult(Irs.Values.Where(r => r.DeliveryId == id && r.Status != "cancelled").Sum(r => decimal.Parse(r.BillableQty, System.Globalization.CultureInfo.InvariantCulture)));
    public Dictionary<Guid, PriceListDto> Pls { get; } = [];
    public Dictionary<Guid, SalesQuoteDto> Qts { get; } = [];
    public Dictionary<Guid, SalesOrderDto> Sos { get; } = [];
    public Dictionary<Guid, CreditCheckDto> Ccs { get; } = [];
    public Dictionary<Guid, SalesDeliveryDto> Dels { get; } = [];
    public Dictionary<Guid, InvoiceRequestDto> Irs { get; } = [];
    public Dictionary<Guid, SalesReturnDto> Rets { get; } = [];

    public Task<IReadOnlyList<PriceListDto>> ListPriceListsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PriceListDto>>(Pls.Values.ToList());
    public Task<PriceListDto?> GetPriceListAsync(Guid id, CancellationToken ct) => Task.FromResult(Pls.GetValueOrDefault(id));
    public Task InsertPriceListAsync(PriceListDto p, decimal pr, decimal md, CancellationToken ct) { Pls[p.Id] = p; return Task.CompletedTask; }
    public Task ActivatePriceListAsync(PriceListDto p, Guid ab, CancellationToken ct) { Pls[p.Id] = p with { Status = "active", ApprovedBy = ab, Version = p.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<SalesQuoteDto>> ListQuotesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SalesQuoteDto>>(Qts.Values.ToList());
    public Task<SalesQuoteDto?> GetQuoteAsync(Guid id, CancellationToken ct) => Task.FromResult(Qts.GetValueOrDefault(id));
    public Task InsertQuoteAsync(SalesQuoteDto q, decimal qty, decimal pr, decimal d, decimal tx, decimal t, CancellationToken ct) { Qts[q.Id] = q; return Task.CompletedTask; }
    public Task UpdateQuoteAsync(SalesQuoteDto q, CancellationToken ct) { Qts[q.Id] = q with { Version = q.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<SalesOrderDto>> ListOrdersAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SalesOrderDto>>(Sos.Values.ToList());
    public Task<SalesOrderDto?> GetOrderAsync(Guid id, CancellationToken ct) => Task.FromResult(Sos.GetValueOrDefault(id));
    public Task InsertOrderAsync(SalesOrderDto o, decimal qty, decimal pr, decimal d, decimal tx, decimal t, CancellationToken ct) { Sos[o.Id] = o; return Task.CompletedTask; }
    public Task UpdateOrderAsync(SalesOrderDto o, decimal qty, decimal del, decimal b, decimal pr, decimal d, decimal t, CancellationToken ct) { Sos[o.Id] = o with { Version = o.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<CreditCheckDto>> ListCreditChecksAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CreditCheckDto>>(Ccs.Values.ToList());
    public Task<CreditCheckDto?> GetCreditCheckAsync(Guid id, CancellationToken ct) => Task.FromResult(Ccs.GetValueOrDefault(id));
    public Task InsertCreditCheckAsync(CreditCheckDto c, decimal lim, decimal exp, decimal amt, CancellationToken ct) { Ccs[c.Id] = c; return Task.CompletedTask; }
    public Task UpdateCreditCheckAsync(CreditCheckDto c, CancellationToken ct) { Ccs[c.Id] = c with { Version = c.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<SalesDeliveryDto>> ListDeliveriesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SalesDeliveryDto>>(Dels.Values.ToList());
    public Task<SalesDeliveryDto?> GetDeliveryAsync(Guid id, CancellationToken ct) => Task.FromResult(Dels.GetValueOrDefault(id));
    public Task InsertDeliveryAsync(SalesDeliveryDto d, decimal q, CancellationToken ct) { Dels[d.Id] = d; return Task.CompletedTask; }
    public Task UpdateDeliveryAsync(SalesDeliveryDto d, decimal rq, CancellationToken ct) { Dels[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }

    public Task<IReadOnlyList<InvoiceRequestDto>> ListInvoiceRequestsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvoiceRequestDto>>(Irs.Values.ToList());
    public Task<InvoiceRequestDto?> FindInvoiceRequestByRefAsync(string r, CancellationToken ct) => Task.FromResult(Irs.Values.FirstOrDefault(x => x.RequestRef == r));
    public Task InsertInvoiceRequestAsync(InvoiceRequestDto r, decimal q, decimal a, CancellationToken ct) { Irs[r.Id] = r; return Task.CompletedTask; }

    public Task<IReadOnlyList<SalesReturnDto>> ListReturnsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SalesReturnDto>>(Rets.Values.ToList());
    public Task<SalesReturnDto?> GetReturnAsync(Guid id, CancellationToken ct) => Task.FromResult(Rets.GetValueOrDefault(id));
    public Task InsertReturnAsync(SalesReturnDto r, decimal q, CancellationToken ct) { Rets[r.Id] = r; return Task.CompletedTask; }
    public Task UpdateReturnAsync(SalesReturnDto r, CancellationToken ct) { Rets[r.Id] = r with { Version = r.Version + 1 }; return Task.CompletedTask; }
}
