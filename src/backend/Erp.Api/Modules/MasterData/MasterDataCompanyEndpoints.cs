using Erp.Api.Http;
using Erp.Api.Platform;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.MasterData.Application;
using Erp.Core.Modules.MasterData.Contracts;

namespace Erp.Api.Modules.MasterData;

public sealed record CreateExchangeRateRequest(string RateType, string FromCurrency, string ToCurrency, string QuoteBasis, string Rate, DateOnly EffectiveDate, string SourceName);
public sealed record SaveCoaAccountRequest(string Code, string Name, string AccountType, string NormalSide, bool Postable, string Status, DateOnly EffectiveFrom, DateOnly? EffectiveTo, Guid? ParentId);
public sealed record SaveRoleBindingRequest(string RegimeId, int FiscalYear, string AccountRole, Guid AccountId, IReadOnlyList<string> RequiredDimensions, string BindingStatus);

[Capability("MDM-04")]
[Capability("MDM-06")]
public static class MasterDataCompanyEndpoints
{
    public static RouteGroupBuilder MapCompanyMasterData(this RouteGroupBuilder company)
    {
        var mdm = company.MapGroup("/master-data").WithTags("MasterData");
        mdm.MapGet("/fx-rates", async (FxRateAdministration h, string? rateType, DateOnly? asOf, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListRatesAsync(rateType, asOf, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListFxRates");
        mdm.MapPost("/fx-rates", async (HttpContext http, FxRateAdministration h, CreateExchangeRateRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateRateAsync(new(b.RateType, b.FromCurrency, b.ToCurrency, b.QuoteBasis, b.Rate, b.EffectiveDate, b.SourceName), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateFxRate").RequireIdempotency("mdm.fx_rate.create").WithEntityVersion();
        mdm.MapPost("/fx-rates/{rateId:guid}/approve", async (HttpContext http, FxRateAdministration h, Guid rateId, CancellationToken ct) =>
        {
            var r = await h.ApproveRateAsync(rateId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveFxRate").RequireIdempotency("mdm.fx_rate.approve").WithEntityVersion(true);

        mdm.MapGet("/coa/accounts", async (CoaAdministration h, string? afterCode, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListAccountsAsync(afterCode, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<CoaAccountDto>(items, items.Count == s ? items[^1].Code : null));
        }).WithName("ListCoaAccounts");
        mdm.MapPost("/coa/accounts", async (HttpContext http, CoaAdministration h, SaveCoaAccountRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveAccountAsync(new(null, null, b.Code, b.Name, b.AccountType, b.NormalSide, b.Postable, b.Status, b.EffectiveFrom, b.EffectiveTo, b.ParentId), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateCoaAccount").RequireIdempotency("mdm.coa.create").WithEntityVersion();
        mdm.MapPut("/coa/accounts/{accountId:guid}", async (HttpContext http, CoaAdministration h, Guid accountId, SaveCoaAccountRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveAccountAsync(new(accountId, http.Request.RequireIfMatch(), b.Code, b.Name, b.AccountType, b.NormalSide, b.Postable, b.Status, b.EffectiveFrom, b.EffectiveTo, b.ParentId), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("UpdateCoaAccount").RequireIdempotency("mdm.coa.edit").WithEntityVersion(true);
        mdm.MapGet("/coa/role-bindings", async (CoaAdministration h, string? regimeId, int? fiscalYear, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListRoleBindingsAsync(regimeId, fiscalYear, ct).ConfigureAwait(false) })).WithName("ListCoaRoleBindings");
        mdm.MapPut("/coa/role-bindings", async (CoaAdministration h, SaveRoleBindingRequest b, CancellationToken ct) =>
            TypedResults.Ok(await h.SaveRoleBindingAsync(new(b.RegimeId, b.FiscalYear, b.AccountRole, b.AccountId, b.RequiredDimensions, b.BindingStatus), ct).ConfigureAwait(false)))
            .WithName("SaveCoaRoleBinding").RequireIdempotency("mdm.coa.role_bind");
        return company;
    }
}
