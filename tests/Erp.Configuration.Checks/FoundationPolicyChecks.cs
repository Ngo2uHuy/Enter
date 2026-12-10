using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Foundation;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Reference;
using Erp.Core.Platform.Transactions;

namespace Erp.Configuration.Checks;

/// <summary>Deferred FND-01..06 policy checks, chỉ compile trong coding và chạy tại WP-10.</summary>
[Capability("FND-01")]
[Capability("FND-02")]
[Capability("FND-03")]
[Capability("FND-04")]
[Capability("FND-05")]
[Capability("FND-06")]
internal static class FoundationPolicyChecks
{
    public static async Task RunAsync()
    {
        var fx = new Fixture();
        var first = await fx.Tenants.ProvisionAsync(new("prov-key-0001", "ACME", "Acme VN", "S1-STD", "vn-hn", "owner@acme.vn", "Owner"), "c1", default);
        var retry = await fx.Tenants.ProvisionAsync(new("prov-key-0001", "ACME", "Acme VN", "S1-STD", "vn-hn", "owner@acme.vn", "Owner"), "c2", default);
        Assert(first.CreatedNew && !retry.CreatedNew && first.Tenant.Id == retry.Tenant.Id, "Retry provisioning must not create a second tenant.");

        var posted = new Fixture();
        posted.Entities.Entity = posted.Entities.Entity with { HasPostedJournals = true };
        await Reject(() => posted.Legal.ProposeChangeAsync(new(posted.Entities.Entity.Id, 1, "Acme VN", "0101234567", "USD", "TT99", "Switch currency"), default), "fnd.company.locked_after_posting");

        var maker = new Fixture();
        var proposed = await maker.Legal.ProposeChangeAsync(new(maker.Entities.Entity.Id, 1, "Acme VN JSC", "0101234567", "VND", "TT99", "Update tax code"), default);
        await Reject(() => maker.Legal.ApproveChangeAsync(maker.Entities.Entity.Id, new(proposed.Id, 1, proposed.Checksum, "Self approve"), default), "fnd.approval.independent_required");

        var checker = new Fixture(actor: Id(4));
        checker.Entities.Change = proposed;
        var updated = await checker.Legal.ApproveChangeAsync(checker.Entities.Entity.Id, new(proposed.Id, 1, proposed.Checksum, "Independent approve"), default);
        Assert(updated.LegalName == "Acme VN JSC" && updated.Version == 2, "Independent approval must update legal entity.");

        var limit = new Fixture();
        limit.TenantStore.Entitlement = limit.TenantStore.Entitlement with { MaxCompanies = 1 };
        limit.Entities.ActiveCount = 1;
        await Reject(() => limit.Legal.CreateAsync(new(null, "CO2", "Company 2", null, "VN", "VND", "Asia/Ho_Chi_Minh", 1, "TT99"), default), "fnd.entitlement.company_limit_reached");

        var org = new Fixture(companyScope: true);
        org.OrgStore.Cycle = true;
        await Reject(() => org.OrgUnits.SaveOrgUnitAsync(new(org.OrgStore.Unit.Id, 1, "B1", "Branch 1", "branch", Id(90), null, "active", new DateOnly(2026, 1, 1), null), default), "fnd.org_unit.cycle_detected");
        await Reject(() => org.OrgUnits.SaveOrgUnitAsync(new(null, null, "B2", "Branch 2", "branch", null, null, "active", new DateOnly(2026, 5, 1), new DateOnly(2026, 1, 1)), default), "platform.validation.failed");

        var wh = new Fixture(companyScope: true);
        await Reject(() => wh.Warehouses.SaveWarehouseAsync(new(null, null, "WH1", "Main WH", Id(999), "standard", false, "active"), default), "platform.resource.not_found");
        var createdWh = await wh.Warehouses.SaveWarehouseAsync(new(null, null, "WH1", "Main WH", wh.OrgStore.Unit.Id, "standard", false, "active"), default);
        Assert(createdWh.Code == "WH1" && !createdWh.AllowNegativeStock, "Warehouse must default to company-scoped non-negative stock.");
    }

    private static void Assert(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static async Task Reject(Func<Task> action, string code)
    {
        try { await action().ConfigureAwait(false); }
        catch (ErpException exception) when (exception.Error.Code == code) { return; }
        throw new InvalidOperationException("Expected FND rejection: " + code);
    }
    private static Guid Id(int value) => Guid.Parse("00000000-0000-0000-0000-" + value.ToString("D12", System.Globalization.CultureInfo.InvariantCulture));

    private sealed class Fixture
    {
        public TenantStub TenantStore { get; } = new();
        public LegalStub Entities { get; } = new();
        public OrgStub OrgStore { get; } = new();
        public TenantAdministration Tenants { get; }
        public LegalEntityAdministration Legal { get; }
        public OrgUnitAdministration OrgUnits { get; }
        public WarehouseAdministration Warehouses { get; }
        public Fixture(Guid? actor = null, bool companyScope = false)
        {
            var accessor = new ExecutionScopeAccessor();
            accessor.Set(companyScope ? ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(actor ?? Id(3)), "fnd-check")
                : ExecutionScope.ForTenant(new(Id(1)), new(actor ?? Id(3)), "fnd-check"));
            var clock = new Clock();
            var ids = new UuidV7Generator(clock);
            var sink = new Sink();
            var tx = new Transactions();
            var perm = new PermStub();
            var idem = new IdempotencyCompletion(new IdempotencyContext(), new NoIdem());
            Tenants = new(tx, TenantStore, perm, accessor);
            Legal = new(tx, Entities, TenantStore, new CurStub(), perm, accessor, ids, sink, sink, idem);
            OrgUnits = new(tx, OrgStore, perm, accessor, ids, sink, idem);
            Warehouses = new(tx, OrgStore, perm, accessor, ids, sink, idem);
        }
    }

    private sealed class Clock : IClock { public DateTimeOffset UtcNow => new(2026, 12, 8, 8, 0, 0, TimeSpan.Zero); }
    private sealed class Transactions : ITransactionRunner { public Guid CurrentTransactionId => Guid.Empty; public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => w(ct); public Task<T> ReadAsync<T>(Func<CancellationToken, Task<T>> w, CancellationToken ct) => w(ct); }
    private sealed class PermStub : IPermissionService { public Task<bool> HasAsync(PermissionKey p, CancellationToken ct) => Task.FromResult(true); public Task RequireAsync(PermissionKey p, CancellationToken ct) => Task.CompletedTask; public Task<IReadOnlyCollection<string>> GetEffectiveAsync(CancellationToken ct) => Task.FromResult<IReadOnlyCollection<string>>([]); }
    private sealed class Sink : IAuditWriter, IOutboxWriter { public Task WriteAsync(AuditEntry e, CancellationToken ct) => Task.CompletedTask; public Task<Guid> AppendAsync(IntegrationEvent e, CancellationToken ct) => Task.FromResult(Guid.NewGuid()); }
    private sealed class CurStub : ICurrencyCatalog { public Task<Currency?> FindAsync(string c, CancellationToken ct) => Task.FromResult<Currency?>(c == "USD" ? new Currency("USD", 2) : c == "VND" ? new Currency("VND", 0) : null); }
    private sealed class NoIdem : IIdempotencyService { public Task<ClaimOutcome> ClaimAsync(IdempotencyRequest r, CancellationToken ct) => throw new NotSupportedException(); public Task LockOwnedAsync(IdempotencyRequest r, Guid t, CancellationToken ct) => throw new NotSupportedException(); public Task CompleteAsync(IdempotencyRequest r, Guid t, IdempotencyResult res, CancellationToken ct) => throw new NotSupportedException(); public Task FailAsync(IdempotencyRequest r, Guid t, ErpError e, CancellationToken ct) => throw new NotSupportedException(); public Task ReleaseAsync(IdempotencyRequest r, Guid t, CancellationToken ct) => throw new NotSupportedException(); }
    private sealed class TenantStub : IFoundationTenantStore
    {
        private readonly Dictionary<string, TenantInfo> _prov = [];
        public TenantEntitlement Entitlement { get; set; } = new(Id(1), "S1-STD", 25, 3, 50, 600, ["FND"], 14, null, "active", 1);
        public Task<TenantInfo?> GetCurrentTenantAsync(CancellationToken ct) => Task.FromResult<TenantInfo?>(null);
        public Task<TenantEntitlement> GetEntitlementAsync(CancellationToken ct) => Task.FromResult(Entitlement);
        public Task<ProvisionedTenantResult> ProvisionTenantAsync(ProvisionTenantCommand c, string corr, CancellationToken ct)
        {
            if (_prov.TryGetValue(c.ProvisioningKey, out var existing)) return Task.FromResult(new ProvisionedTenantResult(existing, false, null, null));
            var created = new TenantInfo(Id(50), c.Code, c.Name, "active", "pending_owner", c.PlanId, c.HomeRegion, "cell-1", 1, null, new Clock().UtcNow, 1);
            _prov[c.ProvisioningKey] = created;
            return Task.FromResult(new ProvisionedTenantResult(created, true, null, null));
        }
        public Task<TenantInfo> SuspendTenantAsync(Guid id, long v, string r, string corr, CancellationToken ct) => throw new NotSupportedException();
        public Task<TenantEntitlement> ConfigureEntitlementAsync(Guid id, ConfigureEntitlementCommand c, string corr, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class LegalStub : ILegalEntityStore
    {
        public LegalEntity Entity { get; set; } = new(Id(2), null, "ACME", "Acme VN", null, "VN", "VND", "Asia/Ho_Chi_Minh", 1, "TT99", "active", 1);
        public LegalEntityChange? Change { get; set; }
        public int ActiveCount { get; set; }
        public Task<IReadOnlyList<EntityGroup>> ListGroupsAsync(string? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<EntityGroup>>([]);
        public Task<bool> GroupExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(true);
        public Task InsertGroupAsync(EntityGroup g, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<LegalEntity>> ListLegalEntitiesAsync(string? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<LegalEntity>>([Entity]);
        public Task<LegalEntity?> GetLegalEntityAsync(Guid id, CancellationToken ct) => Task.FromResult<LegalEntity?>(Entity.Id == id ? Entity : null);
        public Task<int> CountActiveCompaniesAsync(CancellationToken ct) => Task.FromResult(ActiveCount);
        public Task InsertLegalEntityAsync(LegalEntity e, CancellationToken ct) { Entity = e; return Task.CompletedTask; }
        public Task<IReadOnlyList<LegalEntityChange>> ListChangesAsync(Guid id, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<LegalEntityChange>>(Change is null ? [] : [Change]);
        public Task<LegalEntityChange?> GetChangeAsync(Guid id, CancellationToken ct) => Task.FromResult<LegalEntityChange?>(Change?.Id == id ? Change : null);
        public Task InsertChangeAsync(LegalEntityChange c, CancellationToken ct) { Change = c; return Task.CompletedTask; }
        public Task ApplyChangeAsync(LegalEntity cur, LegalEntityChange c, CancellationToken ct) { Entity = cur with { LegalName = c.LegalName, TaxRegistration = c.TaxRegistration, FunctionalCurrency = c.FunctionalCurrency, AccountingRegime = c.AccountingRegime, Version = cur.Version + 1 }; return Task.CompletedTask; }
    }
    private sealed class OrgStub : IOrgStructureStore
    {
        public OrgUnit Unit { get; set; } = new(Id(90), "HQ", "Headquarters", "branch", null, null, null, "active", new DateOnly(2026, 1, 1), null, 1);
        public Warehouse? Wh { get; set; }
        public bool Cycle { get; set; }
        public Task<IReadOnlyList<OrgUnit>> ListOrgUnitsAsync(DateOnly? asOf, string? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<OrgUnit>>([Unit]);
        public Task<OrgUnit?> GetOrgUnitAsync(Guid id, CancellationToken ct) => Task.FromResult<OrgUnit?>(Unit.Id == id ? Unit : null);
        public Task<bool> WouldCreateOrgCycleAsync(Guid id, Guid? p, CancellationToken ct) => Task.FromResult(Cycle);
        public Task InsertOrgUnitAsync(OrgUnit u, CancellationToken ct) { Unit = u; return Task.CompletedTask; }
        public Task UpdateOrgUnitAsync(OrgUnit u, CancellationToken ct) { Unit = u with { Version = u.Version + 1 }; return Task.CompletedTask; }
        public Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(string? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<Warehouse>>(Wh is null ? [] : [Wh]);
        public Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken ct) => Task.FromResult<Warehouse?>(Wh?.Id == id ? Wh : null);
        public Task InsertWarehouseAsync(Warehouse w, CancellationToken ct) { Wh = w; return Task.CompletedTask; }
        public Task UpdateWarehouseAsync(Warehouse w, CancellationToken ct) { Wh = w with { Version = w.Version + 1 }; return Task.CompletedTask; }
        public Task<IReadOnlyList<WarehouseLocation>> ListLocationsAsync(Guid id, string? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<WarehouseLocation>>([]);
        public Task InsertLocationAsync(WarehouseLocation l, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<CompanyMemberView>> ListCompanyMembersAsync(Guid? a, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CompanyMemberView>>([]);
    }
}
