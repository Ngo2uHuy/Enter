using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Sales.Application;

[Capability("SAL-02")]
public sealed class SalesOrderService(ITransactionRunner tx, ISalesStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<SalesOrderDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { SalUtil.RequireCompany(scopes); await perms.RequireAsync(SalesPermissions.OrderView, c).ConfigureAwait(false); return await store.ListOrdersAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<SalesOrderDto> GetAsync(Guid id, CancellationToken ct) => tx.ReadAsync(async c =>
    {
        SalUtil.RequireCompany(scopes);
        await perms.RequireAsync(SalesPermissions.OrderView, c).ConfigureAwait(false);
        return await store.GetOrderAsync(id, c).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales order"));
    }, ct);

    // Legacy shape retained; maxDiscT never grants a client-supplied discount limit.
    public Task<SalesOrderDto> CreateAsync(string no, Guid custId, Guid itemId, string qtyT, string prT, string discT, string maxDiscT, string taxT, string cur, DateOnly date, bool consignment, CancellationToken ct0)
        => CreateAsync(no, custId, cur, date, consignment, [new(itemId, null, qtyT, prT, discT, taxT, date)], true, ct0);

    public Task<SalesOrderDto> CreateAsync(string no, Guid custId, string currency, DateOnly date, bool consignment,
        IReadOnlyList<SalesOrderLineInput> inputs, bool submit, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        SalUtil.RequireCompany(scopes);
        await perms.RequireAsync(SalesPermissions.OrderCreate, ct).ConfigureAwait(false);
        if (submit) await perms.RequireAsync(SalesPermissions.OrderSubmit, ct).ConfigureAwait(false);
        await RequireCustomerAsync(custId, ct).ConfigureAwait(false);
        var cur = SalUtil.Txt(currency, "currencyCode", 3).ToUpperInvariant();
        var lines = await BuildLinesAsync(inputs, cur, date, [], ct).ConfigureAwait(false);
        var first = lines[0];
        var dto = Summarize(new SalesOrderDto(ids.NewId(), SalUtil.Txt(no, "orderNo", 64).ToUpperInvariant(), custId,
            first.ItemId, "0", "0", "0", "0", first.UnitPrice, first.DiscountPct, first.TaxRate, "0", cur, date,
            consignment, 1, submit ? "submitted" : "draft", scopes.Current.RequiredUser.Value, null, 1), lines);
        await store.InsertOrderAsync(dto, SalUtil.Dec(dto.Quantity), SalUtil.Dec(dto.UnitPrice), SalUtil.Dec(dto.DiscountPct), SalUtil.Dec(dto.TaxRate), SalUtil.Dec(dto.TotalAmount), ct).ConfigureAwait(false);
        await store.SaveOrderLinesAsync(dto.Id, lines, ct).ConfigureAwait(false);
        await CompleteAsync(dto, "created", 201, ct).ConfigureAwait(false);
        return dto;
    }, ct0);

    public Task<SalesOrderDto> SubmitAsync(Guid id, long version, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        SalUtil.RequireCompany(scopes);
        await perms.RequireAsync(SalesPermissions.OrderSubmit, ct).ConfigureAwait(false);
        var cur = await LockAsync(id, version, ct).ConfigureAwait(false);
        if (cur.Status != "draft") throw StateError();
        await RequireCustomerAsync(cur.CustomerPartyId, ct).ConfigureAwait(false);
        var lines = await BuildLinesAsync(cur.Lines.Select(ToInput).ToArray(), cur.CurrencyCode, cur.OrderDate, cur.Lines, ct).ConfigureAwait(false);
        return await SaveAsync(Summarize(cur with { Status = "submitted" }, lines), "submitted", ct).ConfigureAwait(false);
    }, ct0);

    public Task<SalesOrderDto> ApproveAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        SalUtil.RequireCompany(scopes);
        await perms.RequireAsync(SalesPermissions.OrderApprove, ct).ConfigureAwait(false);
        var cur = await LockAsync(id, ver, ct).ConfigureAwait(false);
        if (cur.Status != "submitted") throw StateError();
        var actor = scopes.Current.RequiredUser.Value;
        if (cur.CreatedBy == actor || cur.LastAmendedBy == actor) throw SalUtil.Sod("Creator/amender cannot approve own SO (SAL-02).");
        await RequireCustomerAsync(cur.CustomerPartyId, ct).ConfigureAwait(false);
        var lines = await BuildLinesAsync(cur.Lines.Select(ToInput).ToArray(), cur.CurrencyCode, cur.OrderDate, cur.Lines, ct).ConfigureAwait(false);
        var delivered = SumStored(lines.Select(l => l.DeliveredQty));
        var status = delivered == 0m ? "approved" : lines.All(l => SalUtil.Dec(l.Quantity) == SalUtil.Dec(l.DeliveredQty)) ? "delivered" : "partially_delivered";
        return await SaveAsync(Summarize(cur with { Status = status, ApprovedBy = actor }, lines), "approved", ct).ConfigureAwait(false);
    }, ct0);

    public Task<SalesOrderDto> AmendAsync(Guid id, long ver, string qtyT, string prT, string discT, CancellationToken ct0)
        => ChangeAsync(id, ver, null, (qtyT, prT, discT), false, ct0);
    public Task<SalesOrderDto> AmendAsync(Guid id, long ver, IReadOnlyList<SalesOrderLineInput> lines, CancellationToken ct0)
        => ChangeAsync(id, ver, lines, null, false, ct0);
    public Task<SalesOrderDto> EditDraftAsync(Guid id, long ver, IReadOnlyList<SalesOrderLineInput> lines, CancellationToken ct0)
        => ChangeAsync(id, ver, lines, null, true, ct0);

    private Task<SalesOrderDto> ChangeAsync(Guid id, long version, IReadOnlyList<SalesOrderLineInput>? inputs,
        (string Qty, string Price, string Discount)? legacy, bool draft, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        SalUtil.RequireCompany(scopes);
        await perms.RequireAsync(draft ? SalesPermissions.OrderEdit : SalesPermissions.OrderAmend, ct).ConfigureAwait(false);
        var cur = await LockAsync(id, version, ct).ConfigureAwait(false);
        if (draft ? cur.Status != "draft" : cur.Status is not ("approved" or "partially_delivered" or "submitted")) throw StateError();
        if (legacy is { } values)
        {
            if (cur.Lines.Count != 1) throw SalUtil.Bad("lines", "Use line identifiers to amend a multi-line order.");
            inputs = [ToInput(cur.Lines[0]) with { Quantity = values.Qty, UnitPrice = values.Price, DiscountPct = values.Discount }];
        }
        await RequireCustomerAsync(cur.CustomerPartyId, ct).ConfigureAwait(false);
        var lines = await BuildLinesAsync(inputs ?? [], cur.CurrencyCode, cur.OrderDate, cur.Lines, ct).ConfigureAwait(false);
        var next = Summarize(cur with { RevisionNo = cur.RevisionNo + 1, Status = draft ? "draft" : "submitted", ApprovedBy = null, LastAmendedBy = scopes.Current.RequiredUser.Value }, lines);
        return await SaveAsync(next, draft ? "edited" : "amended", ct).ConfigureAwait(false);
    }, ct0);

    private async Task<IReadOnlyList<SalesOrderLineDto>> BuildLinesAsync(IReadOnlyList<SalesOrderLineInput> inputs, string currency,
        DateOnly date, IReadOnlyList<SalesOrderLineDto> previous, CancellationToken ct)
    {
        if (date == default) throw SalUtil.Bad("orderDate", "Required.");
        if (inputs is null || inputs.Count is < 1 or > 100) throw SalUtil.Bad("lines", "An order requires 1 to 100 lines.");
        var lines = new List<SalesOrderLineDto>(inputs.Count);
        var seen = new HashSet<Guid>();
        var policies = new Dictionary<(Guid ItemId, Guid? UomId, Guid? PriceListId), SalesLinePolicy>();
        foreach (var input in inputs)
        {
            if (input is null || input.ItemId == Guid.Empty || input.DeliveryDate < date) throw SalUtil.Bad("lines", "Item and delivery date on/after order date are required.");
            var old = input.Id.HasValue ? previous.SingleOrDefault(l => l.Id == input.Id) : null;
            if (input.Id.HasValue && old is null) throw SalUtil.Bad("lines.id", "Line does not belong to this order.");
            var id = old?.Id ?? ids.NewId();
            if (!seen.Add(id)) throw SalUtil.Bad("lines.id", "Duplicate line identifier.");
            var policyKey = (input.ItemId, input.UomId, input.PriceListId);
            if (!policies.TryGetValue(policyKey, out var policy))
            {
                policy = await store.GetLinePolicyAsync(input.ItemId, input.UomId, input.PriceListId, currency, date, ct).ConfigureAwait(false)
                    ?? throw SalUtil.Bad("lines", "Active item/UOM conversion and approved effective price list in this company/currency are required.");
                policies.Add(policyKey, policy);
            }
            if (!DecimalText.TryParse(input.Quantity, 8, 20, out var qty) || !DecimalText.TryParse(input.UnitPrice, 8, 20, out var price)
                || !DecimalText.TryParse(input.DiscountPct, 6, 10, out var disc) || !DecimalText.TryParse(input.TaxRate, 6, 10, out var tax))
                throw SalUtil.Bad("lines", "Invalid decimal values.");
            var baseQty = RoundingPolicy.Multiply(qty, policy.ConversionFactor, "quantity");
            if (!RoundingPolicy.IsAtScale(qty, policy.QuantityScale) || !RoundingPolicy.IsAtScale(baseQty, policy.BaseQuantityScale))
                throw SalUtil.Bad("quantity", "Quantity is not representable in the selected/base UOM.");
            if (price != RoundingPolicy.Multiply(policy.BaseUnitPrice, policy.ConversionFactor, "unitPrice"))
                throw SalUtil.Bad("unitPrice", "Unit price must match the approved price list and UOM conversion.");
            var (net, vat, total) = SalesMath.ComputeLineTotals(qty, price, disc, policy.MaxDiscountPct, tax, policy.MinorUnit);
            foreach (var amount in new[] { baseQty, net, vat, total })
                if (!DecimalText.TryParse(DecimalText.Format(amount), 8, 20, out _)) throw SalUtil.Bad("lines", "Computed amount exceeds storage precision.");
            var delivered = old is null ? 0m : SalUtil.Dec(old.DeliveredQty);
            var billed = old is null ? 0m : SalUtil.Dec(old.BilledQty);
            if (qty < Math.Max(delivered, billed)) throw new ErpException(new ErpError("sal.order.below_delivered", ErrorKind.Conflict, "Cannot amend below fulfilled quantity."));
            if (old is not null && (delivered > 0m || billed > 0m)
                && (input.ItemId != old.ItemId || policy.UomId != old.UomId || policy.BaseUomId != old.BaseUomId
                    || policy.ConversionFactor != SalUtil.Dec(old.ConversionFactor) || price != SalUtil.Dec(old.UnitPrice)
                    || disc != SalUtil.Dec(old.DiscountPct) || tax != SalUtil.Dec(old.TaxRate)))
                throw SalUtil.Bad("lines", "Fulfilled line identity and price/tax snapshots are immutable; use adjustment documents.");
            lines.Add(new(id, lines.Count + 1, input.ItemId, policy.UomId, policy.BaseUomId, DecimalText.Format(policy.ConversionFactor),
                DecimalText.Format(qty), DecimalText.Format(baseQty), DecimalText.Format(delivered), DecimalText.Format(billed),
                DecimalText.Format(price), DecimalText.Format(disc), DecimalText.Format(policy.MaxDiscountPct), DecimalText.Format(tax),
                DecimalText.Format(net), DecimalText.Format(vat), DecimalText.Format(total), input.DeliveryDate, policy.PriceListId, policy.PriceListVersion, policy.MinorUnit)
            { QuantityScale = policy.QuantityScale, BaseQuantityScale = policy.BaseQuantityScale });
        }
        if (previous.Any(l => !seen.Contains(l.Id) && (SalUtil.Dec(l.DeliveredQty) > 0m || SalUtil.Dec(l.BilledQty) > 0m)))
            throw SalUtil.Bad("lines", "Cannot remove a fulfilled line.");
        return lines;
    }

    private async Task RequireCustomerAsync(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty || !await store.IsActiveCustomerAsync(id, ct).ConfigureAwait(false)) throw SalUtil.Bad("customerPartyId", "Active customer in scope is required.");
    }
    private async Task<SalesOrderDto> LockAsync(Guid id, long version, CancellationToken ct)
    {
        var order = await store.LockOrderAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales order"));
        if (order.Version != version) throw new ErpException(PlatformErrors.VersionMismatch());
        return order;
    }
    private async Task<SalesOrderDto> SaveAsync(SalesOrderDto next, string action, CancellationToken ct)
    {
        await store.UpdateOrderAsync(next, SalUtil.Dec(next.Quantity), SalUtil.Dec(next.DeliveredQty), SalUtil.Dec(next.BilledQty), SalUtil.Dec(next.UnitPrice), SalUtil.Dec(next.DiscountPct), SalUtil.Dec(next.TotalAmount), ct).ConfigureAwait(false);
        await store.SaveOrderLinesAsync(next.Id, next.Lines, ct).ConfigureAwait(false);
        var saved = next with { Version = next.Version + 1 };
        await CompleteAsync(saved, action, 200, ct).ConfigureAwait(false);
        return saved;
    }
    private async Task CompleteAsync(SalesOrderDto order, string action, int status, CancellationToken ct)
    {
        await audit.WriteAsync(new AuditEntry($"sal.order.{action}", "sal.order", order.Id, "SAL-02", $"{order.OrderNo}; revision {order.RevisionNo}; {order.Lines.Count} lines"), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(status, "sal.order", order.Id, order.Version, null, null, null, null), ct).ConfigureAwait(false);
    }
    private static SalesOrderLineInput ToInput(SalesOrderLineDto line) => new(line.ItemId, line.UomId, line.Quantity, line.UnitPrice, line.DiscountPct, line.TaxRate, line.DeliveryDate, line.PriceListId, line.Id);
    private static ErpException StateError() => new(new ErpError("sal.order.invalid_state", ErrorKind.Conflict, "Order state does not allow this command."));
    internal static SalesOrderDto Summarize(SalesOrderDto order, IReadOnlyList<SalesOrderLineDto> lines)
    {
        var qty = SumStored(lines.Select(l => l.Quantity));
        var delivered = SumStored(lines.Select(l => l.DeliveredQty));
        return order with
        {
            ItemId = lines[0].ItemId,
            UnitPrice = lines[0].UnitPrice,
            DiscountPct = lines[0].DiscountPct,
            TaxRate = lines[0].TaxRate,
            Quantity = DecimalText.Format(qty),
            DeliveredQty = DecimalText.Format(delivered),
            RemainingQty = DecimalText.Format(qty - delivered),
            BilledQty = DecimalText.Format(SumStored(lines.Select(l => l.BilledQty))),
            TotalAmount = DecimalText.Format(SumStored(lines.Select(l => l.TotalAmount))),
            Lines = lines
        };
    }
    private static decimal SumStored(IEnumerable<string> values)
    {
        decimal sum;
        try { sum = values.Sum(SalUtil.Dec); }
        catch (OverflowException ex) { throw new ErpException(PlatformErrors.NumericOverflow("lines"), ex); }
        if (!DecimalText.TryParse(DecimalText.Format(sum), 8, 20, out _)) throw SalUtil.Bad("lines", "Order totals exceed storage precision.");
        return sum;
    }
}
