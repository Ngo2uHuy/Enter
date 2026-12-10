using Erp.Api.Http;
using Erp.Api.Platform;
using Erp.Api.Security;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Workflow.Application;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Modules.Workflow;

public sealed record ProposeApprovalPolicyRequest(string DocumentType, string CurrencyCode, string N0Amount, string N1Amount,
    string N2Amount, string Level1RoleCode, string Level2RoleCode, string Level3RoleCode, bool RequireStepUpAboveN1, string Reason);
public sealed record CreateDelegationRequest(Guid DelegateUserId, IReadOnlyList<string> DocumentTypes, string MaxAmount,
    string CurrencyCode, DateTimeOffset? StartsAt, int DurationDays, string Reason);
public sealed record SubmitApprovalRequest(string DocumentType, Guid DocumentId, long DocumentVersion,
    string DocumentChecksum, string GrossAmount, string CurrencyCode, string ApprovalRate, string? Reason);
public sealed record DecideApprovalRequest(long ExpectedDocumentVersion, string ExpectedDocumentChecksum, string? Reason, Guid? DelegationId);

[Capability("WFL-01")]
[Capability("WFL-02")]
[Capability("WFL-04")]
public static class WorkflowEndpoints
{
    public static RouteGroupBuilder MapCompanyWorkflow(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/workflow").WithTags("Workflow");
        g.MapGet("/policies", async (ApprovalPolicyAdministration h, string? documentType, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(documentType, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListApprovalPolicies");
        g.MapPost("/policies", async (HttpContext http, ApprovalPolicyAdministration h, ProposeApprovalPolicyRequest b, CancellationToken ct) =>
        {
            var r = await h.ProposeAsync(new(b.DocumentType, b.CurrencyCode, b.N0Amount, b.N1Amount, b.N2Amount, b.Level1RoleCode, b.Level2RoleCode, b.Level3RoleCode, b.RequireStepUpAboveN1, b.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("ProposeApprovalPolicy").RequireIdempotency("wfl.policy.propose").WithEntityVersion();
        g.MapPost("/policies/{policyId:guid}/approve", async (HttpContext http, ApprovalPolicyAdministration h, Guid policyId, CancellationToken ct) =>
        {
            var r = await h.ApproveAsync(policyId, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("ApproveApprovalPolicy").RequireIdempotency("wfl.policy.approve").WithEntityVersion(true);

        g.MapGet("/delegations", async (ApprovalDelegationAdministration h, Guid? delegateUserId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(delegateUserId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListApprovalDelegations");
        g.MapPost("/delegations", async (HttpContext http, ApprovalDelegationAdministration h, CreateDelegationRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(new(b.DelegateUserId, b.DocumentTypes, b.MaxAmount, b.CurrencyCode, b.StartsAt, b.DurationDays, b.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateApprovalDelegation").RequireIdempotency("wfl.delegation.create").WithEntityVersion();
        g.MapPost("/delegations/{delegationId:guid}/revoke", async (HttpContext http, ApprovalDelegationAdministration h, Guid delegationId, IamReasonRequest b, CancellationToken ct) =>
        {
            var r = await h.RevokeAsync(delegationId, http.Request.RequireIfMatch(), b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("RevokeApprovalDelegation").RequireIdempotency("wfl.delegation.revoke").WithEntityVersion(true);
        MapRequestEndpoints(g);
        return company;
    }

    private static void MapRequestEndpoints(RouteGroupBuilder g)
    {
        g.MapGet("/requests", async (ApprovalWorkflowService h, string? state, string? documentType, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(state, documentType, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListApprovalRequests");
        g.MapGet("/requests/{requestId:guid}", async (HttpContext http, ApprovalWorkflowService h, Guid requestId, CancellationToken ct) =>
        {
            var r = await h.GetAsync(requestId, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("GetApprovalRequest").WithEntityVersion();
        g.MapPost("/requests", async (HttpContext http, ApprovalWorkflowService h, SubmitApprovalRequest b, CancellationToken ct) =>
        {
            var r = await h.SubmitAsync(new(b.DocumentType, b.DocumentId, b.DocumentVersion, b.DocumentChecksum, b.GrossAmount, b.CurrencyCode, b.ApprovalRate, b.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("SubmitApprovalRequest").RequireIdempotency("wfl.request.submit").WithEntityVersion();
        foreach (var act in new[] { "approve", "reject" })
        {
            g.MapPost("/requests/{requestId:guid}/" + act, async (HttpContext http, ApprovalWorkflowService h, Guid requestId, DecideApprovalRequest b, CancellationToken ct) =>
            {
                var sid = http.User.ToAuthenticatedPrincipal().SessionId ?? throw SessionErrors.Required();
                var r = await h.DecideAsync(new(requestId, http.Request.RequireIfMatch(), b.ExpectedDocumentVersion, b.ExpectedDocumentChecksum, b.Reason, b.DelegationId), act == "approve", sid, ct).ConfigureAwait(false);
                http.Response.SetETag(r.Version);
                return TypedResults.Ok(r);
            }).WithName("ApprovalRequest_" + act).RequireIdempotency("wfl.request." + act).WithEntityVersion(true);
        }
    }
}
