using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Crm.Application;

namespace Erp.Api.Modules.Crm;

public sealed record CreateLeadRequest(string LeadCode, string FullName, string? CompanyName, string? Email, string? Phone, string SourceChannel);
public sealed record ConvertLeadRequest(Guid PartyId);
public sealed record UpdateConsentRequest(bool MarketingConsent, bool OptOut, string? ConsentProofHash);
public sealed record CreateOpportunityRequest(string OppCode, Guid PartyId, string Title, string ProbabilityPct, string ExpectedAmount, string CurrencyCode, DateOnly ExpectedCloseDate);
public sealed record AdvanceOpportunityRequest(string Stage, string ProbabilityPct, string? CloseReason);
public sealed record CreateActivityRequest(string SubjectType, Guid SubjectId, string ActivityType, string Title, DateTimeOffset DueAt, string Timezone, Guid? DelegateUserId);

[Capability("CRM-01")]
[Capability("CRM-02")]
[Capability("CRM-03")]
[Capability("CRM-04")]
public static class CrmEndpoints
{
    public static RouteGroupBuilder MapCompanyCrm(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/crm").WithTags("CRM");
        g.MapGet("/leads", async (CrmService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListLeadsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCrmLeads");
        g.MapPost("/leads", async (HttpContext http, CrmService h, CreateLeadRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateLeadAsync(b.LeadCode, b.FullName, b.CompanyName, b.Email, b.Phone, b.SourceChannel, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateCrmLead").RequireIdempotency("crm.lead.create").WithEntityVersion();
        g.MapPost("/leads/{id:guid}/convert", async (HttpContext http, CrmService h, Guid id, ConvertLeadRequest b, CancellationToken ct) =>
        {
            var r = await h.ConvertLeadAsync(id, http.Request.RequireIfMatch(), b.PartyId, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ConvertCrmLead").RequireIdempotency("crm.lead.convert").WithEntityVersion(true);

        g.MapGet("/contacts", async (CrmService h, Guid? partyId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListContactsAsync(partyId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCrmContacts");
        g.MapPost("/contacts/{id:guid}/consent", async (HttpContext http, CrmService h, Guid id, UpdateConsentRequest b, CancellationToken ct) =>
        {
            var r = await h.UpdateConsentAsync(id, http.Request.RequireIfMatch(), b.MarketingConsent, b.OptOut, b.ConsentProofHash, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("UpdateCrmContactConsent").RequireIdempotency("crm.consent.edit").WithEntityVersion(true);

        g.MapGet("/opportunities", async (CrmService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListOpportunitiesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCrmOpportunities");
        g.MapPost("/opportunities", async (HttpContext http, CrmService h, CreateOpportunityRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateOpportunityAsync(b.OppCode, b.PartyId, b.Title, b.ProbabilityPct, b.ExpectedAmount, b.CurrencyCode, b.ExpectedCloseDate, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateCrmOpportunity").RequireIdempotency("crm.opportunity.create").WithEntityVersion();
        g.MapPost("/opportunities/{id:guid}/advance", async (HttpContext http, CrmService h, Guid id, AdvanceOpportunityRequest b, CancellationToken ct) =>
        {
            var r = await h.AdvanceOpportunityAsync(id, http.Request.RequireIfMatch(), b.Stage, b.ProbabilityPct, b.CloseReason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("AdvanceCrmOpportunity").RequireIdempotency("crm.opportunity.advance").WithEntityVersion(true);

        g.MapGet("/activities", async (CrmService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListActivitiesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListCrmActivities");
        g.MapPost("/activities", async (HttpContext http, CrmService h, CreateActivityRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateActivityAsync(b.SubjectType, b.SubjectId, b.ActivityType, b.Title, b.DueAt, b.Timezone, b.DelegateUserId, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateCrmActivity").RequireIdempotency("crm.activity.create").WithEntityVersion();
        return company;
    }
}
