using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.MidMarketExtensions.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.MidMarketExtensions.Application;

public interface IMidMarketExtensionsStore
{
    Task<IReadOnlyList<ConfigOverrideDto>> ListConfigOverridesAsync(int limit, CancellationToken ct);
    Task InsertConfigOverrideAsync(ConfigOverrideDto dto, Guid createdBy, CancellationToken ct);
    Task<IReadOnlyList<CustomFieldDefDto>> ListCustomFieldsAsync(string? entityType, int limit, CancellationToken ct);
    Task<int> CountIndexedFieldsAsync(string entityType, CancellationToken ct);
    Task InsertCustomFieldAsync(CustomFieldDefDto dto, Guid createdBy, CancellationToken ct);
    Task<IReadOnlyList<FeatureFlagDto>> ListFeatureFlagsAsync(int limit, CancellationToken ct);
    Task UpsertFeatureFlagAsync(FeatureFlagDto dto, Guid updatedBy, CancellationToken ct);
    Task<IReadOnlyList<WebhookEndpointDto>> ListWebhooksAsync(int limit, CancellationToken ct);
    Task InsertWebhookAsync(WebhookEndpointDto dto, Guid createdBy, CancellationToken ct);
    Task<OcrDraftDto?> GetOcrDraftAsync(Guid id, CancellationToken ct);
    Task InsertOcrDraftAsync(OcrDraftDto dto, decimal amount, decimal tax, CancellationToken ct);
    Task UpdateOcrDraftAsync(OcrDraftDto dto, CancellationToken ct);
    Task<IReadOnlyList<BlanketContractDto>> ListBlanketContractsAsync(int limit, CancellationToken ct);
    Task<BlanketContractDto?> GetBlanketContractAsync(Guid id, CancellationToken ct);
    Task InsertBlanketContractAsync(BlanketContractDto dto, decimal committed, CancellationToken ct);
    Task UpdateBlanketContractAsync(BlanketContractDto dto, decimal released, CancellationToken ct);
    Task<IReadOnlyList<LotSerialControlDto>> ListLotsAsync(int limit, CancellationToken ct);
    Task<LotSerialControlDto?> GetLotAsync(Guid id, CancellationToken ct);
    Task InsertLotAsync(LotSerialControlDto dto, decimal stdCost, Guid createdBy, CancellationToken ct);
    Task<IReadOnlyList<CloseAllocationControlDto>> ListCloseControlsAsync(string? periodYm, int limit, CancellationToken ct);
    Task<CloseAllocationControlDto?> GetCloseControlAsync(Guid id, CancellationToken ct);
    Task InsertCloseControlAsync(CloseAllocationControlDto dto, decimal src, decimal alloc, CancellationToken ct);
    Task UpdateCloseControlAsync(CloseAllocationControlDto dto, decimal alloc, CancellationToken ct);
}

[Capability("FND-07"), Capability("MDM-07"), Capability("MDM-08"), Capability("WFL-02"), Capability("WFL-03"), Capability("WFL-04"), Capability("WFL-05"), Capability("DOC-05")]
[Capability("CRM-05"), Capability("CRM-06"), Capability("CRM-07"), Capability("SAL-08"), Capability("PUR-02"), Capability("PUR-07"), Capability("PUR-08"), Capability("PUR-09")]
[Capability("INV-07"), Capability("INV-08"), Capability("INV-09"), Capability("INV-10"), Capability("FIN-10"), Capability("FIN-11"), Capability("FIN-12")]
[Capability("AR-05"), Capability("AR-06"), Capability("AR-07"), Capability("AP-06"), Capability("AP-07"), Capability("CAS-06"), Capability("CAS-07"), Capability("AST-05")]
[Capability("INT-02"), Capability("INT-03"), Capability("INT-04"), Capability("INT-05"), Capability("BIA-03"), Capability("BIA-04"), Capability("OPS-05")]
[Capability("EXT-01"), Capability("EXT-02"), Capability("EXT-05"), Capability("UXD-06"), Capability("UXD-07"), Capability("CFG-04"), Capability("CFG-05"), Capability("CFG-06"), Capability("CFG-09"), Capability("CFG-10"), Capability("CFG-12"), Capability("WEB-07")]
public sealed class MidMarketExtensionsService(
    ITransactionRunner transactions, IMidMarketExtensionsStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public const int MaxIndexedFieldsPerEntity = 8;

    public static bool IsSafeRuleExpression(string? expr)
    {
        if (string.IsNullOrWhiteSpace(expr)) return true;
        if (expr.Length > 256) return false;
        var lowered = expr.ToLowerInvariant();
        string[] forbidden = ["select ", "insert ", "update ", "delete ", "drop ", "eval(", "function(", "=>", ";", "--", "/*"];
        return !forbidden.Any(lowered.Contains);
    }

    public Task<IReadOnlyList<ConfigOverrideDto>> ListConfigOverridesAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(MidMarketPermissions.ConfigOverrideManage, ct).ConfigureAwait(false); return await store.ListConfigOverridesAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<ConfigOverrideDto> CreateConfigOverrideAsync(string scopeLevel, Guid scopeRefId, string configKey, string valueJson, DateOnly effectiveFrom, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(MidMarketPermissions.ConfigOverrideManage, ct).ConfigureAwait(false);
            if (scopeLevel is not ("group" or "company" or "site")) throw Invalid("scopeLevel", "group|company|site.");
            var dto = new ConfigOverrideDto(ids.NewId(), scopeLevel, scopeRefId, Text(configKey, "configKey", 128), Text(valueJson, "valueJson", 4000), 1, effectiveFrom, "active", 1);
            await store.InsertConfigOverrideAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ext.config_override.created", "ext.config_override", dto.Id, "FND-07", dto.ConfigKey), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ext.config_override", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<CustomFieldDefDto> CreateCustomFieldAsync(string entityType, string stableFieldId, string dataType, bool isIndexed, bool isPii, bool isRequired, string? ruleExpression, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(MidMarketPermissions.CustomFieldManage, ct).ConfigureAwait(false);
            if (dataType is not ("text" or "decimal" or "date" or "boolean" or "enum")) throw Invalid("dataType", "Invalid type.");
            if (!IsSafeRuleExpression(ruleExpression)) throw new ErpException(new ErpError("cfg.rule.unsafe_expression", ErrorKind.Validation, "CFG-05 rejects JS/SQL evaluation in rule expressions."));
            var ent = Text(entityType, "entityType", 64);
            if (isIndexed && await store.CountIndexedFieldsAsync(ent, ct).ConfigureAwait(false) >= MaxIndexedFieldsPerEntity)
                throw new ErpException(new ErpError("ext.custom_field.index_budget_exceeded", ErrorKind.Conflict, "Indexed custom field budget exceeded (EXT-01/CFG-04)."));
            var dto = new CustomFieldDefDto(ids.NewId(), ent, Text(stableFieldId, "stableFieldId", 64), dataType, isIndexed, isPii, isRequired, ruleExpression?.Trim(), "active", 1);
            await store.InsertCustomFieldAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ext.custom_field.created", "ext.custom_field", dto.Id, "EXT-01", dto.StableFieldId), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ext.custom_field", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<FeatureFlagDto> UpsertFeatureFlagAsync(string flagKey, int rolloutPercent, bool killSwitch, string cohortSeed, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(MidMarketPermissions.FeatureFlagManage, ct).ConfigureAwait(false);
            if (rolloutPercent is < 0 or > 100) throw Invalid("rolloutPercent", "0..100.");
            var dto = new FeatureFlagDto(ids.NewId(), Text(flagKey, "flagKey", 64), killSwitch ? 0 : rolloutPercent, killSwitch, Text(cohortSeed, "cohortSeed", 64), 1, 1);
            await store.UpsertFeatureFlagAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("cfg.feature_flag.upserted", "cfg.feature_flag", dto.Id, "CFG-09", dto.FlagKey), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "cfg.feature_flag", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<WebhookEndpointDto> CreateWebhookAsync(string endpointCode, string targetUrl, string eventTopics, string signingSecretRef, int replayWindowSeconds, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(MidMarketPermissions.WebhookManage, ct).ConfigureAwait(false);
            var url = Text(targetUrl, "targetUrl", 500);
            if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) throw Invalid("targetUrl", "HTTPS required.");
            if (replayWindowSeconds is < 30 or > 3600) throw Invalid("replayWindowSeconds", "30..3600.");
            var dto = new WebhookEndpointDto(ids.NewId(), Text(endpointCode, "endpointCode", 64), url, Text(eventTopics, "eventTopics", 500), Text(signingSecretRef, "signingSecretRef", 128), replayWindowSeconds, "active", 1);
            await store.InsertWebhookAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("int.webhook.created", "int.webhook", dto.Id, "INT-03", dto.EndpointCode), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "int.webhook", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<OcrDraftDto> CreateOcrDraftAsync(Guid sourceDocumentId, string documentKind, string extractedAmount, string extractedTax, string currencyCode, string provenanceHash, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(MidMarketPermissions.OcrDraftVerify, ct).ConfigureAwait(false);
            if (documentKind is not ("supplier_invoice" or "receipt" or "expense")) throw Invalid("documentKind", "Invalid kind.");
            var amt = NonNeg(extractedAmount, "extractedAmount");
            var tax = NonNeg(extractedTax, "extractedTax");
            var hash = Text(provenanceHash, "provenanceHash", 128);
            if (hash.Length < 16) throw Invalid("provenanceHash", "Min 16 chars.");
            var dto = new OcrDraftDto(ids.NewId(), sourceDocumentId, documentKind, DecimalText.Format(amt), DecimalText.Format(tax), Currency(currencyCode), hash, "draft_unverified", null, scopes.Current.RequiredUser.Value, 1);
            await store.InsertOcrDraftAsync(dto, amt, tax, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ext.ocr_draft", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<OcrDraftDto> VerifyOcrDraftAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(MidMarketPermissions.OcrDraftVerify, ct).ConfigureAwait(false);
            var cur = await store.GetOcrDraftAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ocr draft"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            var next = cur with { Status = "verified", VerifiedBy = scopes.Current.RequiredUser.Value };
            await store.UpdateOcrDraftAsync(next, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("doc.ocr_draft.verified", "ext.ocr_draft", id, "DOC-05", cur.ProvenanceHash), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ext.ocr_draft", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<IReadOnlyList<BlanketContractDto>> ListBlanketContractsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(MidMarketPermissions.BlanketContractManage, ct).ConfigureAwait(false); return await store.ListBlanketContractsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<BlanketContractDto> CreateBlanketContractAsync(string contractNo, string direction, Guid partyId, string currencyCode, string committedAmount, DateOnly validFrom, DateOnly validTo, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(MidMarketPermissions.BlanketContractManage, ct).ConfigureAwait(false);
            if (direction is not ("sales" or "purchase")) throw Invalid("direction", "sales|purchase.");
            if (validTo < validFrom) throw Invalid("validTo", ">= validFrom.");
            var committed = Pos(committedAmount, "committedAmount");
            var dto = new BlanketContractDto(ids.NewId(), Text(contractNo, "contractNo", 64), direction, partyId, Currency(currencyCode), DecimalText.Format(committed), "0", validFrom, validTo, "active", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertBlanketContractAsync(dto, committed, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "comm.blanket_contract", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<BlanketContractDto> ReleaseBlanketContractAsync(Guid id, long expectedVersion, string releaseAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(MidMarketPermissions.BlanketContractManage, ct).ConfigureAwait(false);
            var cur = await store.GetBlanketContractAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("blanket contract"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            var delta = Pos(releaseAmount, "releaseAmount");
            var committed = Pos(cur.CommittedAmount, "committedAmount");
            var nextReleased = NonNeg(cur.ReleasedAmount, "releasedAmount") + delta;
            if (nextReleased > committed) throw new ErpException(new ErpError("comm.blanket.exceeds_commitment", ErrorKind.Conflict, "Release exceeds blanket contract commitment (SAL-08/PUR-08)."));
            var next = cur with { ReleasedAmount = DecimalText.Format(nextReleased) };
            await store.UpdateBlanketContractAsync(next, nextReleased, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "comm.blanket_contract", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<LotSerialControlDto> RegisterLotSerialAsync(Guid itemId, string lotOrSerialNo, string trackingKind, string ownershipType, string qualityStatus, string standardCost, DateOnly? expiryDate, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(MidMarketPermissions.LotSerialManage, ct).ConfigureAwait(false);
            if (trackingKind is not ("lot" or "serial")) throw Invalid("trackingKind", "lot|serial.");
            if (ownershipType is not ("company" or "supplier_consignment" or "customer_owned")) throw Invalid("ownershipType", "Invalid ownership.");
            if (qualityStatus is not ("released" or "quarantine" or "blocked")) throw Invalid("qualityStatus", "Invalid quality status.");
            var std = NonNeg(standardCost, "standardCost");
            var dto = new LotSerialControlDto(ids.NewId(), itemId, Text(lotOrSerialNo, "lotOrSerialNo", 64), trackingKind, ownershipType, qualityStatus, DecimalText.Format(std), expiryDate, 1);
            await store.InsertLotAsync(dto, std, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "inv.lot_serial", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public static bool CanAllocateLotForIssue(LotSerialControlDto lot) => lot.QualityStatus == "released";
    public static bool CountsInCompanyInventoryAsset(LotSerialControlDto lot) => lot.OwnershipType == "company";

    public Task<IReadOnlyList<CloseAllocationControlDto>> ListCloseControlsAsync(string? periodYm, int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(MidMarketPermissions.CloseControlManage, ct).ConfigureAwait(false); return await store.ListCloseControlsAsync(periodYm, Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<CloseAllocationControlDto> CreateCloseControlAsync(string recordKind, string code, string periodYm, string sourceAmount, string allocatedAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(MidMarketPermissions.CloseControlManage, ct).ConfigureAwait(false);
            if (recordKind is not ("allocation_rule" or "close_checklist" or "payment_proposal" or "dunning_dispute" or "asset_impairment")) throw Invalid("recordKind", "Invalid kind.");
            var src = NonNeg(sourceAmount, "sourceAmount");
            var alloc = NonNeg(allocatedAmount, "allocatedAmount");
            if (recordKind == "allocation_rule" && alloc != src) throw new ErpException(new ErpError("fin.allocation.unbalanced", ErrorKind.Validation, "FIN-10 allocation total must reconcile source amount."));
            var dto = new CloseAllocationControlDto(ids.NewId(), recordKind, Text(code, "code", 64), Text(periodYm, "periodYm", 7), DecimalText.Format(src), DecimalText.Format(alloc), "open", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertCloseControlAsync(dto, src, alloc, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.close_control", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<CloseAllocationControlDto> ApproveCloseControlAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(MidMarketPermissions.CloseControlApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetCloseControlAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("close control"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.OwnerUserId == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Owner cannot self-approve close/payment control."));
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdateCloseControlAsync(next, NonNeg(cur.AllocatedAmount, "allocatedAmount"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fin.close_control", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ext.company_scope")); _ = scopes.Current.RequiredTenant; }
    private void RequireTenant() { _ = scopes.Current.RequiredTenant; _ = scopes.Current.RequiredUser; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static string Currency(string? v) => v is not null && v.Trim().Length == 3 ? v.Trim().ToUpperInvariant() : throw Invalid("currencyCode", "ISO 3.");
    private static decimal Pos(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d > 0m ? d : throw Invalid(f, "> 0.");
    private static decimal NonNeg(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d >= 0m ? d : throw Invalid(f, ">= 0.");
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ext.input.invalid", m));
}
