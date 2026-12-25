using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.EnterpriseGroup.Application;

namespace Erp.Api.Modules.EnterpriseGroup;

public sealed record CreateIcRequest(string IcRefNo, string TxKind, Guid CounterpartyCompanyId, string CurrencyCode, string DueToAmount, string DueFromAmount);
public sealed record SubmitConPackageRequest(string GroupCode, string PeriodYm, Guid EntityCompanyId, string OwnershipPct, string LocalCurrency, string GroupCurrency, string CtaAdjustment, string IcElimDr, string IcElimCr, string NciAmount);
public sealed record CreateEpmScenarioRequest(string ScenarioCode, string PlanKind, int FiscalYear, string RevenueTarget, string EbitdaTarget, string CapexLimit);
public sealed record CreateGrcRiskRequest(string RecordKind, string Code, string Title, string Severity, bool LegalHoldActive);

[Capability("ICO-01"), Capability("CON-01"), Capability("EPM-01"), Capability("GRC-01")]
public static class EnterpriseGroupEndpoints
{
    public static RouteGroupBuilder MapTenantEnterpriseGroup(this RouteGroupBuilder tenant)
    {
        var g = tenant.MapGroup("/consolidation").WithTags("Consolidation");
        g.MapGet("/packages", async (EnterpriseGroupService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPackagesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListConPackages");
        g.MapPost("/packages", async (HttpContext http, EnterpriseGroupService h, SubmitConPackageRequest b, CancellationToken ct) =>
        {
            var r = await h.SubmitConsolidationPackageAsync(b.GroupCode, b.PeriodYm, b.EntityCompanyId, b.OwnershipPct, b.LocalCurrency, b.GroupCurrency, b.CtaAdjustment, b.IcElimDr, b.IcElimCr, b.NciAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("SubmitConPackage").RequireIdempotency("con.package.submit").WithEntityVersion();
        g.MapPost("/packages/{id:guid}/approve", async (HttpContext http, EnterpriseGroupService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveConsolidationPackageAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveConPackage").RequireIdempotency("con.package.approve").WithEntityVersion(true);
        return tenant;
    }

    public static RouteGroupBuilder MapCompanyEnterpriseGroup(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/enterprise-group").WithTags("EnterpriseGroup");
        g.MapGet("/intercompany", async (EnterpriseGroupService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListIcAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListIcTransactions");
        g.MapPost("/intercompany", async (HttpContext http, EnterpriseGroupService h, CreateIcRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateIcTransactionAsync(b.IcRefNo, b.TxKind, b.CounterpartyCompanyId, b.CurrencyCode, b.DueToAmount, b.DueFromAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateIcTransaction").RequireIdempotency("ico.tx.create").WithEntityVersion();
        g.MapPost("/intercompany/{id:guid}/approve", async (HttpContext http, EnterpriseGroupService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveIcSettlementAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveIcSettlement").RequireIdempotency("ico.tx.approve").WithEntityVersion(true);

        g.MapGet("/epm/scenarios", async (EnterpriseGroupService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListScenariosAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListEpmScenarios");
        g.MapPost("/epm/scenarios", async (HttpContext http, EnterpriseGroupService h, CreateEpmScenarioRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateScenarioAsync(b.ScenarioCode, b.PlanKind, b.FiscalYear, b.RevenueTarget, b.EbitdaTarget, b.CapexLimit, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateEpmScenario").RequireIdempotency("epm.scenario.create").WithEntityVersion();
        g.MapPost("/epm/scenarios/{id:guid}/lock", async (HttpContext http, EnterpriseGroupService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.LockScenarioAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("LockEpmScenario").RequireIdempotency("epm.scenario.lock").WithEntityVersion(true);

        g.MapGet("/grc/risks", async (EnterpriseGroupService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListRiskControlsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListGrcRiskControls");
        g.MapPost("/grc/risks", async (HttpContext http, EnterpriseGroupService h, CreateGrcRiskRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateRiskControlAsync(b.RecordKind, b.Code, b.Title, b.Severity, b.LegalHoldActive, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateGrcRiskControl").RequireIdempotency("grc.risk.create").WithEntityVersion();
        return company;
    }
}
