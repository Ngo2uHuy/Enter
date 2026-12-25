using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.MidMarketExtensions.Application;

namespace Erp.Api.Modules.MidMarketExtensions;

public sealed record CreateConfigOverrideRequest(string ScopeLevel, Guid ScopeRefId, string ConfigKey, string ValueJson, DateOnly EffectiveFrom);
public sealed record CreateCustomFieldRequest(string EntityType, string StableFieldId, string DataType, bool IsIndexed, bool IsPii, bool IsRequired, string? RuleExpression);
public sealed record UpsertFeatureFlagRequest(string FlagKey, int RolloutPercent, bool KillSwitch, string CohortSeed);
public sealed record CreateWebhookRequest(string EndpointCode, string TargetUrl, string EventTopics, string SigningSecretRef, int ReplayWindowSeconds);
public sealed record CreateOcrDraftRequest(Guid SourceDocumentId, string DocumentKind, string ExtractedAmount, string ExtractedTax, string CurrencyCode, string ProvenanceHash);
public sealed record CreateBlanketContractRequest(string ContractNo, string Direction, Guid PartyId, string CurrencyCode, string CommittedAmount, DateOnly ValidFrom, DateOnly ValidTo);
public sealed record ReleaseBlanketRequest(string ReleaseAmount);
public sealed record RegisterLotRequest(Guid ItemId, string LotOrSerialNo, string TrackingKind, string OwnershipType, string QualityStatus, string StandardCost, DateOnly? ExpiryDate);
public sealed record CreateCloseControlRequest(string RecordKind, string Code, string PeriodYm, string SourceAmount, string AllocatedAmount);

[Capability("FND-07"), Capability("EXT-01"), Capability("CFG-04"), Capability("CFG-05"), Capability("CFG-09"), Capability("INT-03"), Capability("DOC-05"), Capability("SAL-08"), Capability("PUR-08"), Capability("INV-08"), Capability("FIN-10"), Capability("FIN-11"), Capability("AP-06")]
public static class MidMarketExtensionsEndpoints
{
    public static RouteGroupBuilder MapTenantMidMarketExtensions(this RouteGroupBuilder tenant)
    {
        var g = tenant.MapGroup("/extensions").WithTags("Extensions");
        g.MapPost("/feature-flags", async (HttpContext http, MidMarketExtensionsService h, UpsertFeatureFlagRequest b, CancellationToken ct) =>
        {
            var r = await h.UpsertFeatureFlagAsync(b.FlagKey, b.RolloutPercent, b.KillSwitch, b.CohortSeed, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("UpsertFeatureFlag").RequireIdempotency("cfg.feature_flag.upsert").WithEntityVersion();
        return tenant;
    }

    public static RouteGroupBuilder MapCompanyMidMarketExtensions(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/extensions").WithTags("MidMarketExtensions");
        g.MapGet("/config-overrides", async (MidMarketExtensionsService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListConfigOverridesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListConfigOverrides");
        g.MapPost("/config-overrides", async (HttpContext http, MidMarketExtensionsService h, CreateConfigOverrideRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateConfigOverrideAsync(b.ScopeLevel, b.ScopeRefId, b.ConfigKey, b.ValueJson, b.EffectiveFrom, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateConfigOverride").RequireIdempotency("ext.config_override.create").WithEntityVersion();
        g.MapPost("/custom-fields", async (HttpContext http, MidMarketExtensionsService h, CreateCustomFieldRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateCustomFieldAsync(b.EntityType, b.StableFieldId, b.DataType, b.IsIndexed, b.IsPii, b.IsRequired, b.RuleExpression, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateCustomField").RequireIdempotency("ext.custom_field.create").WithEntityVersion();
        g.MapPost("/webhooks", async (HttpContext http, MidMarketExtensionsService h, CreateWebhookRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateWebhookAsync(b.EndpointCode, b.TargetUrl, b.EventTopics, b.SigningSecretRef, b.ReplayWindowSeconds, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateWebhookEndpoint").RequireIdempotency("int.webhook.create").WithEntityVersion();
        g.MapPost("/ocr-drafts", async (HttpContext http, MidMarketExtensionsService h, CreateOcrDraftRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateOcrDraftAsync(b.SourceDocumentId, b.DocumentKind, b.ExtractedAmount, b.ExtractedTax, b.CurrencyCode, b.ProvenanceHash, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateOcrDraft").RequireIdempotency("doc.ocr_draft.create").WithEntityVersion();
        g.MapPost("/ocr-drafts/{id:guid}/verify", async (HttpContext http, MidMarketExtensionsService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.VerifyOcrDraftAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("VerifyOcrDraft").RequireIdempotency("doc.ocr_draft.verify").WithEntityVersion(true);
        g.MapGet("/blanket-contracts", async (MidMarketExtensionsService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListBlanketContractsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListBlanketContracts");
        g.MapPost("/blanket-contracts", async (HttpContext http, MidMarketExtensionsService h, CreateBlanketContractRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateBlanketContractAsync(b.ContractNo, b.Direction, b.PartyId, b.CurrencyCode, b.CommittedAmount, b.ValidFrom, b.ValidTo, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateBlanketContract").RequireIdempotency("comm.blanket_contract.create").WithEntityVersion();
        g.MapPost("/blanket-contracts/{id:guid}/release", async (HttpContext http, MidMarketExtensionsService h, Guid id, ReleaseBlanketRequest b, CancellationToken ct) =>
        {
            var r = await h.ReleaseBlanketContractAsync(id, http.Request.RequireIfMatch(), b.ReleaseAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ReleaseBlanketContract").RequireIdempotency("comm.blanket_contract.release").WithEntityVersion(true);
        g.MapPost("/lots", async (HttpContext http, MidMarketExtensionsService h, RegisterLotRequest b, CancellationToken ct) =>
        {
            var r = await h.RegisterLotSerialAsync(b.ItemId, b.LotOrSerialNo, b.TrackingKind, b.OwnershipType, b.QualityStatus, b.StandardCost, b.ExpiryDate, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("RegisterLotSerial").RequireIdempotency("inv.lot_serial.register").WithEntityVersion();
        g.MapGet("/close-controls", async (MidMarketExtensionsService h, string? periodYm, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListCloseControlsAsync(periodYm, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCloseControls");
        g.MapPost("/close-controls", async (HttpContext http, MidMarketExtensionsService h, CreateCloseControlRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateCloseControlAsync(b.RecordKind, b.Code, b.PeriodYm, b.SourceAmount, b.AllocatedAmount, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateCloseControl").RequireIdempotency("fin.close_control.create").WithEntityVersion();
        g.MapPost("/close-controls/{id:guid}/approve", async (HttpContext http, MidMarketExtensionsService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveCloseControlAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveCloseControl").RequireIdempotency("fin.close_control.approve").WithEntityVersion(true);
        return company;
    }
}
