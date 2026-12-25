using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Analytics.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Analytics.Application;

public interface IAnalyticsStore
{
    Task<IReadOnlyList<SavedReportDto>> ListReportsAsync(int limit, CancellationToken ct);
    Task InsertReportAsync(SavedReportDto report, CancellationToken ct);
    Task<IReadOnlyList<DashboardConfigDto>> ListDashboardsAsync(int limit, CancellationToken ct);
    Task UpsertDashboardAsync(DashboardConfigDto dashboard, CancellationToken ct);
}

[Capability("BIA-01")]
[Capability("BIA-02")]
public sealed class AnalyticsService(ITransactionRunner transactions, IAnalyticsStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<SavedReportDto>> ListReportsAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(AnalyticsPermissions.ReportView, c).ConfigureAwait(false); return await store.ListReportsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<SavedReportDto> CreateReportAsync(string code, string name, string sourceModule, string filterJson, string asOfMode, string? scheduleCron, CancellationToken ct0)
    {
        var c = Text(code, "code", 64).ToUpperInvariant();
        var n = Text(name, "name", 200);
        var mod = Text(sourceModule, "sourceModule", 32).ToUpperInvariant();
        if (asOfMode is not ("cutoff_date" or "fiscal_period")) throw Invalid("asOfMode", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AnalyticsPermissions.ReportConfigure, ct).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(scheduleCron))
                await permissions.RequireAsync(AnalyticsPermissions.ReportSchedule, ct).ConfigureAwait(false);
            var dto = new SavedReportDto(ids.NewId(), c, n, mod, string.IsNullOrWhiteSpace(filterJson) ? "{}" : filterJson, asOfMode, scheduleCron?.Trim(), scopes.Current.RequiredUser.Value, "active", 1);
            await store.InsertReportAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("bia.report.created", "bia.report", dto.Id, "BIA-01", c), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "bia.report", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<IReadOnlyList<DashboardConfigDto>> ListDashboardsAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(AnalyticsPermissions.DashboardView, c).ConfigureAwait(false); return await store.ListDashboardsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<DashboardConfigDto> SaveDashboardAsync(string roleCode, string title, string widgetsJson, int freshnessSlaSeconds, CancellationToken ct0)
    {
        var rc = Text(roleCode, "roleCode", 64).ToUpperInvariant();
        var t = Text(title, "title", 200);
        if (freshnessSlaSeconds is < 10 or > 86400) throw Invalid("freshnessSlaSeconds", "10..86400.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AnalyticsPermissions.DashboardConfigure, ct).ConfigureAwait(false);
            var dto = new DashboardConfigDto(ids.NewId(), rc, t, string.IsNullOrWhiteSpace(widgetsJson) ? "[]" : widgetsJson, freshnessSlaSeconds, "active", scopes.Current.RequiredUser.Value, DateTimeOffset.UtcNow, 1);
            await store.UpsertDashboardAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("bia.dashboard.saved", "bia.dashboard", dto.Id, "BIA-02", rc), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "bia.dashboard", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("bia.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "bia.input.invalid", m));
}
