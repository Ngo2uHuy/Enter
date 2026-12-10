using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Sales.Application;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Sales.Contracts;

/// <summary>SAL-02/05/06 regression scenarios. Compile during coding; execute only at release verification.</summary>
[Capability("SAL-02")]
[Capability("SAL-05")]
[Capability("SAL-06")]
internal static class SalesLinesChecks
{
    public static async Task RunAsync()
    {
        var scopes = new MutableScopeAccessor();
        void Actor(int actor) => scopes.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(actor)), "sales-lines"));
        Actor(3);
        var tx = new StubTx(); var store = new SalesStoreStub(); var permissions = new StubPerms();
        var ids = new UuidV7Generator(new StubClock()); var audit = new StubAudit();
        var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var orders = new SalesOrderService(tx, store, permissions, scopes, ids, audit, idem);
        var deliveries = new SalesDeliveryService(tx, store, permissions, scopes, ids, audit, idem);
        var invoices = new SalesInvoiceRequestService(tx, store, permissions, scopes, ids, audit, idem);
        var day = new DateOnly(2026, 12, 9);
        store.Customers.Add(Id(60));
        store.Pls[Id(80)] = new(Id(80), "USD-2026", "USD base UOM", Id(20), "0.05", "0.10", "USD", day, day.AddDays(30), "active", Id(3), Id(4), 2);
        store.LinePolicies.Add(new(Id(20), Id(21), Id(21), 1m, 0, 0, Id(80), 2, 0.05m, 0.10m, 2));
        store.LinePolicies.Add(new(Id(20), Id(22), Id(21), 10m, 0, 0, Id(80), 2, 0.05m, 0.10m, 2));
        SalesOrderLineInput Input(int offset = 0) => new(Id(20), Id(21), "3", "0.05", "0", "0.10", day.AddDays(offset), Id(80));
        var hundred = Enumerable.Range(0, 100).Select(i => Input(i)).ToArray();
        var draft = await orders.CreateAsync("SO-100", Id(60), "USD", day, false, hundred, false, default);
        Assert(draft.Status == "draft" && draft.Lines.Count == 100 && draft.Lines.Select(l => l.Id).Distinct().Count() == 100, "100 independent source lines persist, including repeated SKU.");
        Assert(draft.TotalAmount == "17" && draft.Lines.All(l => l.TotalAmount == "0.17"), "USD rounding uses currency minor units and sums rounded line totals.");
        await RejectAsync(() => orders.CreateAsync("SO-101", Id(60), "USD", day, false, [.. hundred, Input()], false, default), "sal.input.invalid");
        await RejectAsync(() => orders.CreateAsync("SO-DATE", Id(60), "USD", day, false, [Input() with { DeliveryDate = day.AddDays(-1) }], false, default), "sal.input.invalid");
        await RejectAsync(() => orders.CreateAsync("SO-CUSTOMER", Id(61), "USD", day, false, [Input()], false, default), "sal.input.invalid");
        await RejectAsync(() => orders.CreateAsync("SO-PRICE", Id(60), "USD", day, false, [Input() with { UnitPrice = "0.01" }], false, default), "sal.input.invalid");
        await RejectAsync(() => orders.CreateAsync("SO-DISCOUNT", Id(60), Id(20), "3", "0.05", "0.20", "1", "0.10", "USD", day, false, default), "sal.discount.exceeds_limit");
        await RejectAsync(() => orders.CreateAsync("SO-EXPIRED", Id(60), "USD", day.AddDays(31), false, [Input(31)], false, default), "sal.input.invalid");
        await RejectAsync(() => orders.CreateAsync("SO-UOM", Id(60), "USD", day, false, [Input() with { UomId = Id(90) }], false, default), "sal.input.invalid");
        var converted = await orders.CreateAsync("SO-CONVERT", Id(60), "USD", day, false, [Input() with { UomId = Id(22), UnitPrice = "0.5", Quantity = "2" }], false, default);
        Assert(converted.Lines[0].BaseQuantity == "20" && converted.Lines[0].ConversionFactor == "10", "Item-specific UOM conversion is snapshotted.");
        await RejectAsync(() => orders.CreateAsync("SO-FRACTION", Id(60), "USD", day, false, [Input() with { Quantity = "0.5" }], false, default), "sal.input.invalid");
        var two = await orders.CreateAsync("SO-TWO", Id(60), "USD", day, false, [Input(), Input(1)], false, default);
        await RejectAsync(() => orders.ApproveAsync(two.Id, two.Version, default), "sal.order.invalid_state");
        two = await orders.SubmitAsync(two.Id, two.Version, default);
        await RejectAsync(() => orders.SubmitAsync(two.Id, two.Version, default), "sal.order.invalid_state");
        await RejectAsync(() => orders.ApproveAsync(two.Id, two.Version, default), "iam.sod.same_actor");
        Actor(4);
        two = await orders.ApproveAsync(two.Id, two.Version, default);
        await RejectAsync(() => deliveries.PostAsync("DO-NOLINE", two.Id, Id(10), "1", day, true, default), "sal.input.invalid");
        var first = two.Lines[0]; var second = two.Lines[1];
        var delivery = await deliveries.PostAsync("DO-FIRST", two.Id, Id(10), "3", day, true, first.Id, default);
        var refreshed = (await store.GetOrderAsync(two.Id, default))!;
        Assert(refreshed.Lines[0].DeliveredQty == "3" && refreshed.Lines[1].DeliveredQty == "0" && refreshed.RemainingQty == "3", "Same SKU on distinct lines retains shipment attribution.");
        await RejectAsync(() => invoices.CreateAsync("IR-WRONG-LINE", two.Id, delivery.Id, "1", second.Id, default), "sal.input.invalid");
        await RejectAsync(() => invoices.CreateAsync("IR-NO-SHIP", two.Id, null, "1", first.Id, default), "sal.input.invalid");
        var invoice1 = await invoices.CreateAsync("IR-1", two.Id, delivery.Id, "1", first.Id, default);
        var invoice2 = await invoices.CreateAsync("IR-2", two.Id, delivery.Id, "2", first.Id, default);
        Assert(invoice1.BillableAmount == "0.06" && invoice2.BillableAmount == "0.11", "Partial invoice rounding residual is allocated exactly once.");
        Assert((await invoices.CreateAsync("IR-1", two.Id, delivery.Id, "1", first.Id, default)).Id == invoice1.Id, "Same request reference replays same invoice request.");
        await RejectAsync(() => invoices.CreateAsync("IR-1", two.Id, delivery.Id, "2", first.Id, default), "sal.invoice.reference_conflict");
        await RejectAsync(() => invoices.CreateAsync("IR-EXCESS", two.Id, delivery.Id, "1", first.Id, default), "sal.invoice.exceeds_billable");
        refreshed = (await store.GetOrderAsync(two.Id, default))!;
        SalesOrderLineInput AsInput(SalesOrderLineDto l) => new(l.ItemId, l.UomId, l.Quantity, l.UnitPrice, l.DiscountPct, l.TaxRate, l.DeliveryDate, l.PriceListId, l.Id);
        await RejectAsync(() => orders.AmendAsync(two.Id, refreshed.Version, [AsInput(second)], default), "sal.input.invalid");
        await RejectAsync(() => orders.AmendAsync(two.Id, refreshed.Version, [AsInput(first) with { DiscountPct = "0.05" }, AsInput(second)], default), "sal.input.invalid");
        var amended = await orders.AmendAsync(two.Id, refreshed.Version, [AsInput(first), AsInput(second) with { Quantity = "4" }], default);
        Assert(amended.ApprovedBy is null && amended.Status == "submitted" && amended.RevisionNo == 2, "Amendment invalidates prior approval.");
        await RejectAsync(() => orders.ApproveAsync(two.Id, amended.Version, default), "iam.sod.same_actor");
        Actor(5);
        amended = await orders.ApproveAsync(two.Id, amended.Version, default);
        Assert(amended.Status == "partially_delivered" && amended.Lines[0].BilledQty == "3", "Reapproval preserves fulfilled source lineage.");
    }
}
