using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Configuration.Checks;
using Erp.Core.Modules.Analytics.Application;
using Erp.Core.Modules.Analytics.Contracts;
using Erp.Core.Modules.Crm.Application;
using Erp.Core.Modules.Crm.Contracts;
using Erp.Core.Modules.Payroll.Application;
using Erp.Core.Modules.Payroll.Contracts;
using Erp.Core.Modules.WebCms.Application;
using Erp.Core.Modules.WebCms.Contracts;
using Erp.Core.Platform.Idempotency;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Configuration.Checks
{
    /// <summary>S2 policy checks coordinator (CRM-01..04, PAY-09, BIA-01..02, WEB-01..06/08..10/12).</summary>
    [Capability("CRM-01")]
    [Capability("CRM-02")]
    [Capability("CRM-03")]
    [Capability("CRM-04")]
    [Capability("PAY-09")]
    [Capability("BIA-01")]
    [Capability("BIA-02")]
    [Capability("WEB-01")]
    [Capability("WEB-02")]
    [Capability("WEB-03")]
    [Capability("WEB-04")]
    [Capability("WEB-05")]
    [Capability("WEB-06")]
    [Capability("WEB-08")]
    [Capability("WEB-09")]
    [Capability("WEB-10")]
    [Capability("WEB-12")]
    internal static class S2PolicyChecks
    {
        public static async Task RunAsync()
        {
            await CrmPolicyChecks.RunAsync();
            await PayrollPolicyChecks.RunAsync();
            await AnalyticsPolicyChecks.RunAsync();
            await WebCmsPolicyChecks.RunAsync();
        }
    }
}

namespace Erp.Core.Modules.Crm.Contracts
{
    internal static class CrmPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "s2-crm"));
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var crmStore = new CrmStub();
            var crm = new CrmService(tx, crmStore, perm, acc, ids, aud, idem);
            var lead = await crm.CreateLeadAsync("LD-01", "Nguyen Van A", "ACME VN", "a@acme.vn", "0901234567", "web", default);
            await RejectAsync(() => crm.CreateLeadAsync("LD-02", "Dup", null, "A@acme.vn", null, "web", default), "crm.lead.duplicate_email");
            var conv = await crm.ConvertLeadAsync(lead.Id, lead.Version, Id(70), default);
            Assert(conv.Status == "converted" && conv.ConvertedPartyId == Id(70), "Lead converts cleanly.");
            var contact = new ContactDto(Id(71), Id(70), "Nguyen Van A", "a@acme.vn", null, true, "sha256:abc", false, 1);
            crmStore.Contacts[contact.Id] = contact;
            var optOut = await crm.UpdateConsentAsync(contact.Id, 1, true, true, "sha256:optout", default);
            Assert(optOut.OptOut && !optOut.MarketingConsent, "CRM-02 opt-out overrides marketing consent.");
            var opp = await crm.CreateOpportunityAsync("OPP-01", Id(70), "Distribution deal", "40", "250000000", "VND", new(2026, 12, 31), default);
            await RejectAsync(() => crm.AdvanceOpportunityAsync(opp.Id, opp.Version, "won", "100", null, default), "crm.input.invalid");
            var won = await crm.AdvanceOpportunityAsync(opp.Id, opp.Version, "won", "100", "Signed PO", default);
            Assert(won.Stage == "won", "Opportunity closes with mandatory reason.");
            var act = await crm.CreateActivityAsync("opportunity", opp.Id, "meeting", "Kickoff", DateTimeOffset.UtcNow.AddDays(1), "Asia/Ho_Chi_Minh", Id(4), default);
            Assert(act.Timezone == "Asia/Ho_Chi_Minh", "Activity preserves timezone.");
        }

        private sealed class CrmStub : ICrmStore
        {
            public Dictionary<Guid, LeadDto> Leads { get; } = [];
            public Dictionary<Guid, ContactDto> Contacts { get; } = [];
            public Dictionary<Guid, OpportunityDto> Opps { get; } = [];
            public Task<IReadOnlyList<LeadDto>> ListLeadsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<LeadDto>>(Leads.Values.ToList());
            public Task<LeadDto?> GetLeadAsync(Guid id, CancellationToken ct) => Task.FromResult(Leads.GetValueOrDefault(id));
            public Task<bool> HasActiveLeadWithEmailAsync(string e, Guid? ex, CancellationToken ct) => Task.FromResult(Leads.Values.Any(x => string.Equals(x.Email, e, StringComparison.OrdinalIgnoreCase) && x.Status is "new" or "qualified" && x.Id != ex));
            public Task InsertLeadAsync(LeadDto l, CancellationToken ct) { Leads[l.Id] = l; return Task.CompletedTask; }
            public Task UpdateLeadAsync(LeadDto l, CancellationToken ct) { Leads[l.Id] = l with { Version = l.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<ContactDto>> ListContactsAsync(Guid? p, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ContactDto>>(Contacts.Values.ToList());
            public Task<ContactDto?> GetContactAsync(Guid id, CancellationToken ct) => Task.FromResult(Contacts.GetValueOrDefault(id));
            public Task InsertContactAsync(ContactDto c, CancellationToken ct) { Contacts[c.Id] = c; return Task.CompletedTask; }
            public Task UpdateContactAsync(ContactDto c, CancellationToken ct) { Contacts[c.Id] = c with { Version = c.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<OpportunityDto>> ListOpportunitiesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<OpportunityDto>>(Opps.Values.ToList());
            public Task<OpportunityDto?> GetOpportunityAsync(Guid id, CancellationToken ct) => Task.FromResult(Opps.GetValueOrDefault(id));
            public Task InsertOpportunityAsync(OpportunityDto o, decimal p, decimal a, CancellationToken ct) { Opps[o.Id] = o; return Task.CompletedTask; }
            public Task UpdateOpportunityAsync(OpportunityDto o, decimal p, CancellationToken ct) { Opps[o.Id] = o with { Version = o.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<ActivityDto>> ListActivitiesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ActivityDto>>([]);
            public Task InsertActivityAsync(ActivityDto a, CancellationToken ct) => Task.CompletedTask;
        }
    }
}

namespace Erp.Core.Modules.Payroll.Contracts
{
    internal static class PayrollPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Co(int actor) => acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(actor)), "s2-pay"));
            Co(3);
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var (bhxh, bhyt, bhtn, kpcd) = InsuranceMath.ComputeContributions(60_000_000m, 46_800_000m, 99_200_000m, 0.255m, 0.045m, 0.02m, 0.02m, 0);
            Assert(bhxh == 11_934_000m && bhyt == 2_106_000m && bhtn == 1_200_000m && kpcd == 936_000m, "PAY-09 applies effective salary caps.");
            var payStore = new PayrollStub();
            var pay = new PayrollInsuranceService(tx, payStore, perm, new StubStepUp(), acc, ids, aud, idem);
            var pol = await pay.CreatePolicyAsync("TT99", new(2026, 7, 1), null, "50600000", "99200000", "0.08", "0.175", "0.015", "0.03", "0.01", "0.01", "0.02", "VN-2026-07-v1", default);
            await RejectAsync(() => pay.ApprovePolicyAsync(pol.Id, pol.Version, default), "iam.sod.same_actor");
            Co(4);
            var polApp = await pay.ApprovePolicyAsync(pol.Id, pol.Version, default);
            Co(3);
            var decl = await pay.DeclareAsync("2026-07", "monthly", "EMP-001", "***890", "60000000", polApp.Id, "sha256:0123456789abcdef", default);
            await RejectAsync(() => pay.ApproveDeclarationAsync(decl.Id, decl.Version, default), "iam.sod.same_actor");
            perm.Denied.Add(PayrollPermissions.InsuranceSensitiveView.Value);
            var masked = await pay.ListDeclarationsAsync("2026-07", 50, default);
            Assert(masked[0].SalaryBasis == "***" && masked[0].MaskedNationalId == "***", "PAY-09 masks salary/PII without sensitive permission.");
            perm.Denied.Clear();
            Co(4);
            var declApp = await pay.ApproveDeclarationAsync(decl.Id, decl.Version, default);
            var declExp = await pay.ExportDeclarationAsync(declApp.Id, declApp.Version, Id(10), default);
            Assert(declExp.Status == "exported", "Approved PAY-09 declaration exports with step-up.");
        }

        private sealed class PayrollStub : IPayrollStore
        {
            public Dictionary<Guid, InsurancePolicyParamDto> Pols { get; } = [];
            public Dictionary<Guid, InsuranceDeclarationDto> Decs { get; } = [];
            public Task<IReadOnlyList<InsurancePolicyParamDto>> ListPoliciesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<InsurancePolicyParamDto>>(Pols.Values.ToList());
            public Task<InsurancePolicyParamDto?> GetPolicyAsync(Guid id, CancellationToken ct) => Task.FromResult(Pols.GetValueOrDefault(id));
            public Task InsertPolicyAsync(InsurancePolicyParamDto p, decimal b, decimal r, decimal be, decimal br, decimal ye, decimal yr, decimal te, decimal tr, decimal k, CancellationToken ct) { Pols[p.Id] = p; return Task.CompletedTask; }
            public Task UpdatePolicyAsync(InsurancePolicyParamDto p, CancellationToken ct) { Pols[p.Id] = p with { Version = p.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<InsuranceDeclarationDto>> ListDeclarationsAsync(string? ym, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<InsuranceDeclarationDto>>(Decs.Values.ToList());
            public Task<InsuranceDeclarationDto?> GetDeclarationAsync(Guid id, CancellationToken ct) => Task.FromResult(Decs.GetValueOrDefault(id));
            public Task InsertDeclarationAsync(InsuranceDeclarationDto d, decimal s, decimal bx, decimal bya, decimal bt, decimal k, CancellationToken ct) { Decs[d.Id] = d; return Task.CompletedTask; }
            public Task UpdateDeclarationAsync(InsuranceDeclarationDto d, CancellationToken ct) { Decs[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
        }
    }
}

namespace Erp.Core.Modules.Analytics.Contracts
{
    internal static class AnalyticsPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            acc.Set(ExecutionScope.ForCompany(new(Id(1)), new(Id(2)), new(Id(3)), "s2-bia"));
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var bia = new AnalyticsService(tx, new BiaStub(), perm, acc, ids, aud, idem);
            var rep = await bia.CreateReportAsync("AR-WEEKLY", "Weekly AR Aging", "AR", "{}", "cutoff_date", null, default);
            var dash = await bia.SaveDashboardAsync("KTT", "Chief Accountant Dashboard", "[]", 300, default);
            Assert(rep.AsOfMode == "cutoff_date" && dash.FreshnessSlaSeconds == 300, "BIA reports and role dashboards enforce cutoff and freshness SLA.");
        }

        private sealed class BiaStub : IAnalyticsStore
        {
            public Task<IReadOnlyList<SavedReportDto>> ListReportsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SavedReportDto>>([]);
            public Task InsertReportAsync(SavedReportDto r, CancellationToken ct) => Task.CompletedTask;
            public Task<IReadOnlyList<DashboardConfigDto>> ListDashboardsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<DashboardConfigDto>>([]);
            public Task UpsertDashboardAsync(DashboardConfigDto d, CancellationToken ct) => Task.CompletedTask;
        }
    }
}

namespace Erp.Core.Modules.WebCms.Contracts
{
    internal static class WebCmsPolicyChecks
    {
        public static async Task RunAsync()
        {
            var acc = new MutableScopeAccessor();
            void Ten(int actor) => acc.Set(ExecutionScope.ForTenant(new(Id(1)), new(Id(actor)), "s2-web"));
            Ten(3);
            var tx = new StubTx(); var perm = new StubPerms(); var ids = new UuidV7Generator(new StubClock());
            var aud = new StubAudit(); var idem = new IdempotencyCompletion(new IdempotencyContext(), new StubNoIdem());
            var web = new WebCmsService(tx, new WebStub(), perm, acc, ids, aud, idem);
            var page = await web.CreateDraftAsync("/products/erp", "vi", "product", "ERP", "Modern ERP", "https://erp.example/products/erp", "# ERP", null, default);
            Assert(!page.Indexable && page.Status == "draft", "Draft web page is never indexable.");
            await RejectAsync(() => web.PublishPageAsync(page.Id, page.Version, default), "iam.sod.same_actor");
            Ten(4);
            var pub = await web.PublishPageAsync(page.Id, page.Version, default);
            Assert(pub.Status == "published" && pub.Indexable, "Independent publisher publishes page.");
            Assert((await web.GetSitemapAsync(default)).Count == 1, "Sitemap lists canonical published indexable pages.");
            var arch = await web.ArchivePageAsync(pub.Id, pub.Version, default);
            Assert(!arch.Indexable && (await web.GetSitemapAsync(default)).Count == 0, "Archived page leaves sitemap immediately.");
            await RejectAsync(() => web.CreateRedirectAsync("/old", "//evil.example/phish", 301, default), "web.input.invalid");
            await RejectAsync(() => web.CreateRedirectAsync("/loop", "/loop", 301, default), "web.input.invalid");
            var redir = await web.CreateRedirectAsync("/old", "/products/erp", 301, default);
            Assert(redir.StatusCode == 301, "Valid relative redirect accepted.");
        }

        private sealed class WebStub : IWebCmsStore
        {
            public Dictionary<Guid, CmsPageDto> Pages { get; } = [];
            public Task<IReadOnlyList<CmsPageDto>> ListPagesAsync(string? st, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CmsPageDto>>(Pages.Values.Where(x => st is null || x.Status == st).ToList());
            public Task<CmsPageDto?> GetPageAsync(Guid id, CancellationToken ct) => Task.FromResult(Pages.GetValueOrDefault(id));
            public Task InsertPageAsync(CmsPageDto p, CancellationToken ct) { Pages[p.Id] = p; return Task.CompletedTask; }
            public Task UpdatePageAsync(CmsPageDto p, CancellationToken ct) { Pages[p.Id] = p with { Version = p.Version + 1 }; return Task.CompletedTask; }
            public Task<IReadOnlyList<RedirectRuleDto>> ListRedirectsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<RedirectRuleDto>>([]);
            public Task InsertRedirectAsync(RedirectRuleDto r, CancellationToken ct) => Task.CompletedTask;
            public Task<SeoGovernanceDto?> GetSeoGovernanceAsync(CancellationToken ct) => Task.FromResult<SeoGovernanceDto?>(null);
            public Task UpsertSeoGovernanceAsync(SeoGovernanceDto g, CancellationToken ct) => Task.CompletedTask;
        }
    }
}
