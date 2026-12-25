using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Treasury.Application;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Treasury.Contracts;

/// <summary>Deferred CAS-02/AP-02 checks. Scoped lookup is simulated; SQL/RLS and lock races require integration verification.</summary>
[Capability("CAS-02")]
[Capability("AP-02")]
internal static class TreasuryApPaymentChecks
{
    public static async Task RunAsync()
    {
        var missing = new Fixture();
        await RejectAsync(() => missing.CreateAsync(Id(71)), "platform.resource.not_found");
        Assert(missing.Store.PaymentWrites == 0, "Unknown or out-of-scope invoice must not create payment.");

        var invalid = new (ApInvoicePaymentEligibility Invoice, string Error)[]
        {
            (Ready with { State = "approved" }, "cas.payment.invoice_not_posted"),
            (Ready with { JournalId = null }, "cas.payment.invoice_not_posted"),
            (Ready with { IsHeld = true }, "ap.invoice.held"),
            (Ready with { LedgerId = Id(51) }, "cas.payment.invoice_mismatch"),
            (Ready with { PartyId = Id(7) }, "cas.payment.invoice_mismatch"),
            (Ready with { CurrencyCode = "USD" }, "cas.payment.invoice_mismatch"),
            (Ready with { OpenAmount = 99m }, "cas.payment.invoice_amount_exceeded"),
            (Ready with { MatchReady = false }, "ap.invoice.match_required"),
        };
        foreach (var (invoice, error) in invalid)
        {
            var create = new Fixture();
            create.Store.ApInvoices[Id(70)] = invoice;
            await RejectAsync(() => create.CreateAsync(), error);
            Assert(create.Store.PaymentWrites == 0, "Ineligible invoice must fail before inserting payment.");

            // The invoice was eligible when proposed; every approval must reread it.
            var approve = new Fixture();
            var draft = await approve.CreateAsync();
            approve.Actor(4);
            approve.Store.ApInvoices[Id(70)] = invoice;
            await RejectAsync(() => approve.Service.ApprovePaymentAsync(draft.Id, draft.Version, default), error);
            Assert(approve.Store.PaymentWrites == 1, "Changed invoice must block approval without mutation.");

            // Eligibility can change again after approval, before a different actor releases.
            var release = new Fixture();
            var proposed = await release.CreateAsync();
            release.Actor(4);
            var approved = await release.Service.ApprovePaymentAsync(proposed.Id, proposed.Version, default);
            release.Actor(5);
            release.Store.ApInvoices[Id(70)] = invoice;
            await RejectAsync(() => release.Service.ReleasePaymentAsync(approved.Id, approved.Version, default), error);
            Assert(release.Store.PaymentWrites == 2, "Changed invoice must block release without mutation.");
        }

        var absent = new Fixture();
        var payment = await absent.CreateAsync();
        absent.Actor(4);
        absent.Store.ApInvoices.Clear();
        await RejectAsync(() => absent.Service.ApprovePaymentAsync(payment.Id, payment.Version, default), "platform.resource.not_found");
        Assert(absent.Store.PaymentWrites == 1, "Scoped lookup returning null after proposal must fail closed.");
        absent.Store.ApInvoices[Id(70)] = Ready;
        var beforeMissing = await absent.Service.ApprovePaymentAsync(payment.Id, payment.Version, default);
        absent.Actor(5);
        absent.Store.ApInvoices.Clear();
        await RejectAsync(() => absent.Service.ReleasePaymentAsync(beforeMissing.Id, beforeMissing.Version, default), "platform.resource.not_found");
        Assert(absent.Store.PaymentWrites == 2, "Scoped lookup returning null after approval must block release.");

        var direction = new Fixture();
        await RejectAsync(() => direction.CreateAsync(direction: "receipt"), "cas.payment.invoice_mismatch");

        var valid = new Fixture();
        var validDraft = await valid.CreateAsync();
        // A second concurrent payment for the same AP invoice must be blocked by reservation before release.
        await RejectAsync(() => valid.CreateAsync(), "cas.payment.invoice_amount_exceeded");
        valid.Actor(4);
        var validApproved = await valid.Service.ApprovePaymentAsync(validDraft.Id, validDraft.Version, default);
        valid.Actor(5);
        var validReleased = await valid.Service.ReleasePaymentAsync(validApproved.Id, validApproved.Version, default);
        Assert(validReleased.State == "released" && validReleased.Version == 3 && validReleased.JournalId == Id(98), "Eligible AP payment posts GL journal on release.");
        Assert(valid.Store.ApInvoices[Id(70)].OpenAmount == 0m, "Released AP payment reduces invoice open amount.");
    }

    private static ApInvoicePaymentEligibility Ready => new(Id(50), Id(6), "VND", "posted", Id(80), false, 100m, true);

    private sealed class Fixture
    {
        private readonly MutableScopeAccessor _scope = new();
        public CasStoreStub Store { get; } = new();
        public TreasuryPaymentService Service { get; }

        public Fixture()
        {
            Actor(3);
            Store.ApInvoices[Id(70)] = Ready;
            Service = new(new StubTx(), Store, new TreasuryPolicyChecks.CasPostStub(), new TreasuryPolicyChecks.CasAccountingStub(), new StubPerms(), _scope, new UuidV7Generator(new StubClock()),
                new StubAudit(), new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem()));
        }

        public void Actor(int actor) => _scope.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(actor)), "cas-ap-check"));
        public Task<CashPaymentDto> CreateAsync(Guid? invoiceId = null, string direction = "payment")
            => Service.CreatePaymentAsync(Id(50), Id(60), direction, new(2026, 12, 10), Id(6), invoiceId ?? Id(70),
                "VND", "100", "Supplier A", "Invoice payment", default);
    }
}
