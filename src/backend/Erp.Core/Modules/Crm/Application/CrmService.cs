using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Crm.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Crm.Application;

public interface ICrmStore
{
    Task<IReadOnlyList<LeadDto>> ListLeadsAsync(int limit, CancellationToken ct);
    Task<LeadDto?> GetLeadAsync(Guid id, CancellationToken ct);
    Task<bool> HasActiveLeadWithEmailAsync(string email, Guid? excludeId, CancellationToken ct);
    Task InsertLeadAsync(LeadDto lead, CancellationToken ct);
    Task UpdateLeadAsync(LeadDto lead, CancellationToken ct);
    Task<IReadOnlyList<ContactDto>> ListContactsAsync(Guid? partyId, int limit, CancellationToken ct);
    Task<ContactDto?> GetContactAsync(Guid id, CancellationToken ct);
    Task InsertContactAsync(ContactDto contact, CancellationToken ct);
    Task UpdateContactAsync(ContactDto contact, CancellationToken ct);
    Task<IReadOnlyList<OpportunityDto>> ListOpportunitiesAsync(int limit, CancellationToken ct);
    Task<OpportunityDto?> GetOpportunityAsync(Guid id, CancellationToken ct);
    Task InsertOpportunityAsync(OpportunityDto opp, decimal prob, decimal amt, CancellationToken ct);
    Task UpdateOpportunityAsync(OpportunityDto opp, decimal prob, CancellationToken ct);
    Task<IReadOnlyList<ActivityDto>> ListActivitiesAsync(int limit, CancellationToken ct);
    Task InsertActivityAsync(ActivityDto activity, CancellationToken ct);
}

[Capability("CRM-01")]
[Capability("CRM-02")]
[Capability("CRM-03")]
[Capability("CRM-04")]
public sealed class CrmService(ITransactionRunner transactions, ICrmStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<LeadDto>> ListLeadsAsync(int limit, CancellationToken ct)
        => ReadAsync(CrmPermissions.LeadView, c => store.ListLeadsAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<LeadDto> CreateLeadAsync(string code, string fullName, string? companyName, string? email, string? phone, string sourceChannel, CancellationToken ct0)
    {
        var c = Text(code, "leadCode", 64).ToUpperInvariant();
        var n = Text(fullName, "fullName", 200);
        var src = Text(sourceChannel, "sourceChannel", 64);
        var mail = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CrmPermissions.LeadCreate, ct).ConfigureAwait(false);
            if (mail is not null && await store.HasActiveLeadWithEmailAsync(mail, null, ct).ConfigureAwait(false))
                throw new ErpException(new ErpError("crm.lead.duplicate_email", ErrorKind.Conflict, "Active lead with this email already exists (CRM-01)."));
            var actor = scopes.Current.RequiredUser.Value;
            var dto = new LeadDto(ids.NewId(), c, n, companyName?.Trim(), mail, phone?.Trim(), src, actor, "new", null, actor, 1);
            await store.InsertLeadAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("crm.lead.created", "crm.lead", dto.Id, "CRM-01", c), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "crm.lead", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<LeadDto> ConvertLeadAsync(Guid id, long expectedVersion, Guid partyId, CancellationToken ct0)
    {
        if (partyId == Guid.Empty) throw Invalid("partyId", "Target party is required.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CrmPermissions.LeadConvert, ct).ConfigureAwait(false);
            var cur = await store.GetLeadAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("crm lead"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status is "converted" or "disqualified")
                throw new ErpException(new ErpError("crm.lead.invalid_state", ErrorKind.Conflict, "Lead cannot be converted again."));
            var next = cur with { Status = "converted", ConvertedPartyId = partyId };
            await store.UpdateLeadAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetLeadAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("crm.lead.converted", "crm.lead", id, "CRM-01", $"Party {partyId:D}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "crm.lead", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);
    }

    public Task<IReadOnlyList<ContactDto>> ListContactsAsync(Guid? partyId, int limit, CancellationToken ct)
        => ReadAsync(CrmPermissions.ContactView, c => store.ListContactsAsync(partyId, Math.Clamp(limit, 1, 100), c), ct);

    public Task<ContactDto> UpdateConsentAsync(Guid id, long expectedVersion, bool marketingConsent, bool optOut, string? proofHash, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CrmPermissions.ConsentEdit, ct).ConfigureAwait(false);
            var cur = await store.GetContactAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("crm contact"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            // Opt-out always overrides marketing consent (CRM-02 / GRC-09).
            var effectiveConsent = !optOut && marketingConsent;
            var next = cur with { MarketingConsent = effectiveConsent, OptOut = optOut, ConsentProofHash = proofHash?.Trim() };
            await store.UpdateContactAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetContactAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("crm.consent.updated", "crm.contact", id, "CRM-02", $"consent={effectiveConsent},optOut={optOut}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "crm.contact", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);

    public Task<IReadOnlyList<OpportunityDto>> ListOpportunitiesAsync(int limit, CancellationToken ct)
        => ReadAsync(CrmPermissions.OpportunityView, c => store.ListOpportunitiesAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<OpportunityDto> CreateOpportunityAsync(string code, Guid partyId, string title, string probText, string amountText, string currency, DateOnly expectedCloseDate, CancellationToken ct0)
    {
        if (partyId == Guid.Empty) throw Invalid("partyId", "Required.");
        if (!DecimalText.TryParse(probText, 2, 3, out var prob) || prob < 0m || prob > 100m) throw Invalid("probabilityPct", "0..100.");
        if (!DecimalText.TryParse(amountText, 8, 20, out var amt) || amt < 0m) throw Invalid("expectedAmount", ">= 0.");
        var c = Text(code, "oppCode", 64).ToUpperInvariant();
        var t = Text(title, "title", 250);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CrmPermissions.OpportunityCreate, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var dto = new OpportunityDto(ids.NewId(), c, partyId, t, "qualification", DecimalText.Format(prob), DecimalText.Format(amt), currency.Trim().ToUpperInvariant(), expectedCloseDate, actor, null, null, actor, 1);
            await store.InsertOpportunityAsync(dto, prob, amt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("crm.opportunity.created", "crm.opportunity", dto.Id, "CRM-03", c), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "crm.opportunity", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<OpportunityDto> AdvanceOpportunityAsync(Guid id, long expectedVersion, string nextStage, string probText, string? closeReason, CancellationToken ct0)
    {
        if (nextStage is not ("qualification" or "proposal" or "negotiation" or "won" or "lost")) throw Invalid("stage", "Invalid stage.");
        if (!DecimalText.TryParse(probText, 2, 3, out var prob) || prob < 0m || prob > 100m) throw Invalid("probabilityPct", "0..100.");
        if (nextStage is "won" or "lost" && string.IsNullOrWhiteSpace(closeReason)) throw Invalid("closeReason", "Close reason required for won/lost (CRM-03).");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(nextStage is "won" or "lost" ? CrmPermissions.OpportunityClose : CrmPermissions.OpportunityAdvance, ct).ConfigureAwait(false);
            var cur = await store.GetOpportunityAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("crm opportunity"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Stage is "won" or "lost") throw new ErpException(new ErpError("crm.opportunity.closed", ErrorKind.Conflict, "Closed opportunity cannot change stage."));
            var next = cur with { Stage = nextStage, ProbabilityPct = DecimalText.Format(prob), CloseReason = closeReason?.Trim() };
            await store.UpdateOpportunityAsync(next, prob, ct).ConfigureAwait(false);
            var saved = await store.GetOpportunityAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("crm.opportunity.updated", "crm.opportunity", id, "CRM-03", nextStage), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "crm.opportunity", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);
    }

    public Task<IReadOnlyList<ActivityDto>> ListActivitiesAsync(int limit, CancellationToken ct)
        => ReadAsync(CrmPermissions.ActivityView, c => store.ListActivitiesAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<ActivityDto> CreateActivityAsync(string subjectType, Guid subjectId, string activityType, string title, DateTimeOffset dueAt, string timezone, Guid? delegateUserId, CancellationToken ct0)
    {
        if (subjectType is not ("lead" or "party" or "opportunity") || subjectId == Guid.Empty) throw Invalid("subject", "Invalid.");
        if (activityType is not ("call" or "meeting" or "task" or "email")) throw Invalid("activityType", "Invalid.");
        var t = Text(title, "title", 250);
        var tz = Text(timezone, "timezone", 64);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(CrmPermissions.ActivityCreate, ct).ConfigureAwait(false);
            var dto = new ActivityDto(ids.NewId(), subjectType, subjectId, activityType, t, dueAt, tz, scopes.Current.RequiredUser.Value, delegateUserId, "open", 1);
            await store.InsertActivityAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("crm.activity.created", "crm.activity", dto.Id, "CRM-04", t), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "crm.activity", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("crm.company_scope")); _ = scopes.Current.RequiredTenant; }
    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "crm.input.invalid", m));
}
