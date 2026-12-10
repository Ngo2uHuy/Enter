using Erp.Core.Modules.Sales.Contracts;

namespace Erp.Core.Modules.Sales.Application;

public interface ISalesStore
{
    Task<IReadOnlyList<PriceListDto>> ListPriceListsAsync(int limit, CancellationToken ct);
    Task<PriceListDto?> GetPriceListAsync(Guid id, CancellationToken ct);
    Task InsertPriceListAsync(PriceListDto p, decimal price, decimal maxDisc, CancellationToken ct);
    Task ActivatePriceListAsync(PriceListDto p, Guid approvedBy, CancellationToken ct);

    Task<IReadOnlyList<SalesQuoteDto>> ListQuotesAsync(int limit, CancellationToken ct);
    Task<SalesQuoteDto?> GetQuoteAsync(Guid id, CancellationToken ct);
    Task InsertQuoteAsync(SalesQuoteDto q, decimal qty, decimal price, decimal disc, decimal tax, decimal tot, CancellationToken ct);
    Task UpdateQuoteAsync(SalesQuoteDto q, CancellationToken ct);

    Task<IReadOnlyList<SalesOrderDto>> ListOrdersAsync(int limit, CancellationToken ct);
    Task<SalesOrderDto?> GetOrderAsync(Guid id, CancellationToken ct);
    Task<SalesOrderDto?> LockOrderAsync(Guid id, CancellationToken ct);
    Task<bool> IsActiveCustomerAsync(Guid customerId, CancellationToken ct);
    Task<SalesLinePolicy?> GetLinePolicyAsync(Guid itemId, Guid? uomId, Guid? priceListId, string currency, DateOnly date, CancellationToken ct);
    Task SaveOrderLinesAsync(Guid orderId, IReadOnlyList<SalesOrderLineDto> lines, CancellationToken ct);
    Task UpdateLineFulfillmentAsync(Guid orderId, Guid lineId, decimal delivered, decimal billed, CancellationToken ct);
    Task<decimal> GetDeliveryBilledQtyAsync(Guid deliveryId, CancellationToken ct);
    Task InsertOrderAsync(SalesOrderDto o, decimal qty, decimal price, decimal disc, decimal tax, decimal tot, CancellationToken ct);
    Task UpdateOrderAsync(SalesOrderDto o, decimal qty, decimal deliv, decimal billed, decimal price, decimal disc, decimal tot, CancellationToken ct);

    Task<IReadOnlyList<CreditCheckDto>> ListCreditChecksAsync(int limit, CancellationToken ct);
    Task<CreditCheckDto?> GetCreditCheckAsync(Guid id, CancellationToken ct);
    Task InsertCreditCheckAsync(CreditCheckDto c, decimal lim, decimal exp, decimal amt, CancellationToken ct);
    Task UpdateCreditCheckAsync(CreditCheckDto c, CancellationToken ct);

    Task<IReadOnlyList<SalesDeliveryDto>> ListDeliveriesAsync(int limit, CancellationToken ct);
    Task<SalesDeliveryDto?> GetDeliveryAsync(Guid id, CancellationToken ct);
    Task InsertDeliveryAsync(SalesDeliveryDto d, decimal qty, CancellationToken ct);
    Task UpdateDeliveryAsync(SalesDeliveryDto d, decimal retQty, CancellationToken ct);

    Task<IReadOnlyList<InvoiceRequestDto>> ListInvoiceRequestsAsync(int limit, CancellationToken ct);
    Task<InvoiceRequestDto?> FindInvoiceRequestByRefAsync(string requestRef, CancellationToken ct);
    Task InsertInvoiceRequestAsync(InvoiceRequestDto r, decimal qty, decimal amt, CancellationToken ct);

    Task<IReadOnlyList<SalesReturnDto>> ListReturnsAsync(int limit, CancellationToken ct);
    Task<SalesReturnDto?> GetReturnAsync(Guid id, CancellationToken ct);
    Task InsertReturnAsync(SalesReturnDto r, decimal qty, CancellationToken ct);
    Task UpdateReturnAsync(SalesReturnDto r, CancellationToken ct);
}
