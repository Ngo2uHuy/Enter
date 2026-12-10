using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.GetJournal;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Configuration.Checks;
using static Erp.Configuration.Checks.PolicyCheckHelpers;

namespace Erp.Core.Modules.Finance.Contracts;

/// <summary>Deferred FIN-07: filter boundaries and authorization. SQL/RLS verified separately at WP-10.</summary>
[Capability("FIN-07")]
internal static class FinanceDrilldownChecks
{
    public static async Task RunAsync()
    {
        var permissions = new StubPerms();
        var queries = new DrilldownQueries();
        var handler = new GetJournalHandler(new StubTx(), permissions, queries);
        var ledgerId = Id(7401); var accountId = Id(7402);
        var filter = new JournalListQuery("posted", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 9), null, 50, ledgerId, accountId);
        await handler.ListAsync(filter, default);
        Assert(queries.Last == filter, "Account drilldown must retain ledger, account, posted state and cutoff.");
        var calls = queries.Calls;
        await RejectAsync(() => handler.ListAsync(filter with { AccountId = Guid.Empty }, default), "platform.validation.failed");
        await RejectAsync(() => handler.ListAsync(filter with { LedgerId = Guid.Empty }, default), "platform.validation.failed");
        await RejectAsync(() => handler.ListAsync(filter with { ToDate = new DateOnly(2026, 11, 30) }, default), "platform.validation.failed");
        Assert(queries.Calls == calls, "Invalid filters must not reach the query port.");
        permissions.Denied.Add(FinancePermissions.ReportDrilldown.Value);
        await RejectAsync(() => handler.ListAsync(filter, default), "platform.authorization.forbidden");
        Assert(queries.Calls == calls, "Account drilldown requires its explicit grant.");
        permissions.Denied.Clear();
        permissions.Denied.Add(FinancePermissions.JournalView.Value);
        await RejectAsync(() => handler.ListAsync(filter, default), "platform.authorization.forbidden");
        Assert(queries.Calls == calls, "Report view does not bypass the journal view grant.");
    }

    private sealed class DrilldownQueries : IFinanceQueries
    {
        public JournalListQuery? Last { get; private set; }
        public int Calls { get; private set; }
        public Task<Page<JournalSummary>> ListJournalsAsync(JournalListQuery query, CancellationToken cancellationToken)
        {
            Last = query; Calls++;
            return Task.FromResult(new Page<JournalSummary>([], null));
        }
        public Task<JournalView?> GetJournalAsync(Guid journalId, CancellationToken cancellationToken) => Task.FromResult<JournalView?>(null);
        public Task<TrialBalanceView?> GetTrialBalanceAsync(TrialBalanceQuery query, CancellationToken cancellationToken) => Task.FromResult<TrialBalanceView?>(null);
    }
}
