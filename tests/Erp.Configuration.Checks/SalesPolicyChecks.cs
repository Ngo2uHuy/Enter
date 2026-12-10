using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Sales.Application;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Sales.Contracts;

/// <summary>Deferred SAL-01..07 (F1 net discount, expiry, credit hold, 100/40/60 backorder, idempotent invoice req) checks; chỉ compile (SEQ-01).</summary>
[Capability("SAL-01")]
[Capability("SAL-02")]
[Capability("SAL-03")]
[Capability("SAL-04")]
[Capability("SAL-05")]
[Capability("SAL-06")]
[Capability("SAL-07")]
internal static class SalesPolicyChecks
{
    public static async Task RunAsync()
    {
        // F1 (POSTING-MATRIX): 100 x 200,000, 5% discount -> net 19,000,000, VAT 10% = 1,900,000, total 20,900,000
        var (net, vat, tot) = SalesMath.ComputeLineTotals(100m, 200_000m, 0.05m, 0.10m, 0.10m, 0);
        Assert(net == 19_000_000m && vat == 1_900_000m && tot == 20_900_000m, "F1 line totals exact.");

        var acc = new MutableScopeAccessor();
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "sal-check"));
        var clk = new StubClock(); var ids = new UuidV7Generator(clk); var tx = new StubTx(); var perm = new StubPerms();
        var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
        var st = new SalesStoreStub();
        var plSvc = new SalesPriceListService(tx, st, perm, acc, ids, aud, idem);
        var qtSvc = new SalesQuoteService(tx, st, perm, acc, clk, ids, aud, idem);
        var soSvc = new SalesOrderService(tx, st, perm, acc, ids, aud, idem);
        var ccSvc = new SalesCreditService(tx, st, perm, acc, clk, ids, aud, idem);
        var delSvc = new SalesDeliveryService(tx, st, perm, acc, ids, aud, idem);
        var irSvc = new SalesInvoiceRequestService(tx, st, perm, acc, ids, aud, idem);
        var retSvc = new SalesReturnService(tx, st, perm, acc, ids, aud, idem);

        // SAL-03 / SAL-01: discount limit, expired quote block
        var pl = await plSvc.CreateAsync("PL-26", "Trade 2026", Id(20), "200000", "0.10", "VND", new(2026, 1, 1), null, default);
        await RejectAsync(() => plSvc.ApproveAsync(pl.Id, pl.Version, default), "iam.sod.same_actor");
        await RejectAsync(() => qtSvc.CreateAsync("QT-BAD", Id(60), Id(20), "10", "200000", "0.25", "0.10", "0.10", "VND", new(2026, 12, 31), default), "sal.discount.exceeds_limit");
        var expQt = await qtSvc.CreateAsync("QT-OLD", Id(60), Id(20), "10", "200000", "0.05", "0.10", "0.10", "VND", new(2026, 12, 1), default);
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "sal-check"));
        await RejectAsync(() => qtSvc.ApproveAsync(expQt.Id, expQt.Version, default), "sal.quote.expired");
        await plSvc.ApproveAsync(pl.Id, pl.Version, default);
        st.Customers.Add(Id(60));
        st.LinePolicies.Add(new(Id(20), Id(21), Id(21), 1m, 0, 0, pl.Id, 2, 200000m, 0.10m, 0));

        // SAL-02 / SAL-04 / SAL-05 / SAL-06 / SAL-07: SO amendment, credit override, 100/40/60 backorder, idempotent invoice req, return cap
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "sal-check"));
        var so = await soSvc.CreateAsync("SO-01", Id(60), Id(20), "100", "200000", "0.05", "0.10", "0.10", "VND", new(2026, 12, 8), false, default);
        await RejectAsync(() => soSvc.ApproveAsync(so.Id, so.Version, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "sal-check"));
        var soApp = await soSvc.ApproveAsync(so.Id, so.Version, default);
        var soAm = await soSvc.AmendAsync(so.Id, soApp.Version, "100", "200000", "0.05", default);
        Assert(soAm.RevisionNo == 2 && soAm.Status == "submitted" && soAm.ApprovedBy is null, "SO amend resets approval.");
        await RejectAsync(() => soSvc.ApproveAsync(so.Id, soAm.Version, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "sal-check"));
        soApp = await soSvc.ApproveAsync(so.Id, soAm.Version, default);

        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "sal-check"));
        var cc = await ccSvc.CheckAsync(so.Id, "10000000", "0", false, default);
        Assert(cc.Status == "held", "Exposure exceeding credit limit must hold.");
        await RejectAsync(() => ccSvc.OverrideHoldAsync(cc.Id, cc.Version, "VIP", 24, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(4)), "sal-check"));
        Assert((await ccSvc.OverrideHoldAsync(cc.Id, cc.Version, "VIP", 24, default)).Status == "overridden", "Independent credit override.");

        var del = await delSvc.PostAsync("DO-01", so.Id, Id(10), "40", new(2026, 12, 8), true, default);
        Assert((await st.GetOrderAsync(so.Id, default))?.RemainingQty == "60", "100 ordered / 40 shipped -> 60 backorder.");
        await RejectAsync(() => delSvc.PostAsync("DO-BAD", so.Id, Id(10), "70", new(2026, 12, 8), true, default), "sal.delivery.exceeds_order");

        var ir1 = await irSvc.CreateAsync("IREQ-01", so.Id, del.Id, "40", default);
        Assert((await irSvc.CreateAsync("IREQ-01", so.Id, del.Id, "40", default)).Id == ir1.Id, "SAL-06 retry idempotent.");

        await RejectAsync(() => retSvc.CreateAsync("RMA-BAD", del.Id, "50", "Broken", default), "sal.return.exceeds_delivery");
        var rma = await retSvc.CreateAsync("RMA-01", del.Id, "5", "Broken", default);
        await RejectAsync(() => retSvc.ApproveAndPostAsync(rma.Id, rma.Version, default), "iam.sod.same_actor");
        acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(5)), "sal-check"));
        Assert((await retSvc.ApproveAndPostAsync(rma.Id, rma.Version, default)).Status == "posted", "RMA posted independently.");
    }
}
