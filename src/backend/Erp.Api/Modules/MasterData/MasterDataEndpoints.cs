using Erp.Api.Http;
using Erp.Api.Platform;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.MasterData.Application;
using Erp.Core.Modules.MasterData.Contracts;

namespace Erp.Api.Modules.MasterData;

public sealed record SavePartyRequest(string Code, string LegalName, string PartyKind, bool IsCustomer, bool IsSupplier, string? TaxId, string? NationalId, string? AddressLine, string? AdminUnitCode, string Status);
public sealed record ProposeBankRequest(string BankName, string? BankCode, string AccountNumber, string AccountHolder, string CurrencyCode);
public sealed record MergePartyRequest(Guid SourcePartyId, long SourceVersion, Guid TargetPartyId, string Reason);
public sealed record CreateUomRequest(string Code, string Name, string Category, int DecimalPrecision);
public sealed record SaveItemRequest(string Sku, string Name, string ItemType, string? CategoryCode, Guid BaseUomId, string ValuationMethod, string? DefaultInventoryRole, string? DefaultRevenueRole, string? DefaultCogsRole, string Status);
public sealed record CreateConversionRequest(Guid FromUomId, Guid ToUomId, string Factor, int RoundingScale);
public sealed record CreatePaymentTermRequest(string Code, string Name, int NetDays, int? CutoffDay, string HolidayPolicy);

[Capability("MDM-01")]
[Capability("MDM-02")]
[Capability("MDM-03")]
[Capability("MDM-05")]
[Capability("MDM-08")]
public static class MasterDataEndpoints
{
    public static RouteGroupBuilder MapTenantMasterData(this RouteGroupBuilder tenant)
    {
        var mdm = tenant.MapGroup("/master-data").WithTags("MasterData");
        mdm.MapGet("/parties", async (PartyAdministration h, string? afterCode, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListAsync(afterCode, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<PartyDto>(items, items.Count == s ? items[^1].Code : null));
        }).WithName("ListParties");
        mdm.MapPost("/parties", async (HttpContext http, PartyAdministration h, SavePartyRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveAsync(new(null, null, b.Code, b.LegalName, b.PartyKind, b.IsCustomer, b.IsSupplier, b.TaxId, b.NationalId, b.AddressLine, b.AdminUnitCode, b.Status), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateParty").RequireIdempotency("mdm.party.create").WithEntityVersion();
        mdm.MapPut("/parties/{partyId:guid}", async (HttpContext http, PartyAdministration h, Guid partyId, SavePartyRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveAsync(new(partyId, http.Request.RequireIfMatch(), b.Code, b.LegalName, b.PartyKind, b.IsCustomer, b.IsSupplier, b.TaxId, b.NationalId, b.AddressLine, b.AdminUnitCode, b.Status), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("UpdateParty").RequireIdempotency("mdm.party.edit").WithEntityVersion(true);
        mdm.MapGet("/parties/{partyId:guid}/banks", async (PartyAdministration h, Guid partyId, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListBankAccountsAsync(partyId, ct).ConfigureAwait(false) })).WithName("ListPartyBanks");
        mdm.MapPost("/parties/{partyId:guid}/banks", async (HttpContext http, PartyAdministration h, Guid partyId, ProposeBankRequest b, CancellationToken ct) =>
        {
            var r = await h.ProposeBankAccountAsync(new(partyId, b.BankName, b.BankCode, b.AccountNumber, b.AccountHolder, b.CurrencyCode), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("ProposePartyBank").RequireIdempotency("mdm.party.bank.create").WithEntityVersion();
        mdm.MapPost("/parties/banks/{bankId:guid}/approve", async (HttpContext http, PartyAdministration h, Guid bankId, CancellationToken ct) =>
        {
            var r = await h.ApproveBankAccountAsync(bankId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApprovePartyBank").RequireIdempotency("mdm.party.bank.approve").WithEntityVersion(true);
        mdm.MapPost("/parties/merge", async (PartyAdministration h, MergePartyRequest b, CancellationToken ct) =>
            TypedResults.Ok(await h.MergeAsync(new(b.SourcePartyId, b.SourceVersion, b.TargetPartyId, b.Reason), ct).ConfigureAwait(false)))
            .WithName("MergeParties").RequireIdempotency("mdm.party.merge");

        mdm.MapGet("/uoms", async (ItemUomAdministration h, string? afterCode, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListUomsAsync(afterCode, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<UomDto>(items, items.Count == s ? items[^1].Code : null));
        }).WithName("ListUoms");
        mdm.MapPost("/uoms", async (HttpContext http, ItemUomAdministration h, CreateUomRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateUomAsync(new(b.Code, b.Name, b.Category, b.DecimalPrecision), ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateUom").RequireIdempotency("mdm.uom.create");
        mdm.MapGet("/items", async (ItemUomAdministration h, string? afterSku, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListItemsAsync(afterSku, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<ItemDto>(items, items.Count == s ? items[^1].Sku : null));
        }).WithName("ListItems");
        mdm.MapPost("/items", async (HttpContext http, ItemUomAdministration h, SaveItemRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveItemAsync(new(null, null, b.Sku, b.Name, b.ItemType, b.CategoryCode, b.BaseUomId, b.ValuationMethod, b.DefaultInventoryRole, b.DefaultRevenueRole, b.DefaultCogsRole, b.Status), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateItem").RequireIdempotency("mdm.item.create").WithEntityVersion();
        mdm.MapGet("/items/{itemId:guid}/conversions", async (ItemUomAdministration h, Guid itemId, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListConversionsAsync(itemId, ct).ConfigureAwait(false) })).WithName("ListItemConversions");
        mdm.MapPost("/items/{itemId:guid}/conversions", async (HttpContext http, ItemUomAdministration h, Guid itemId, CreateConversionRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateConversionAsync(new(itemId, b.FromUomId, b.ToUomId, b.Factor, b.RoundingScale), ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateItemConversion").RequireIdempotency("mdm.uom.conversion.create");
        mdm.MapGet("/terms", async (PaymentTermAdministration h, string? afterCode, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListPaymentTermsAsync(afterCode, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<PaymentTermDto>(items, items.Count == s ? items[^1].Code : null));
        }).WithName("ListPaymentTerms");
        mdm.MapPost("/terms", async (HttpContext http, PaymentTermAdministration h, CreatePaymentTermRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePaymentTermAsync(new(b.Code, b.Name, b.NetDays, b.CutoffDay, b.HolidayPolicy), ct).ConfigureAwait(false);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreatePaymentTerm").RequireIdempotency("mdm.terms.create");
        return tenant;
    }
}
