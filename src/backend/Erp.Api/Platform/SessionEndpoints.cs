using Erp.Api.Http;
using Erp.Api.Security;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Platform;

public sealed record SaveAuthPolicyRequest(bool RequireMfaAdminFinance, bool RequireMfaAllUsers, int StepUpMaxAgeMinutes,
    int SessionIdleMinutes, int SessionAbsoluteHours, string Reason);

[Capability("IAM-01")]
[Capability("CFG-07")]
public static class SessionEndpoints
{
    public static RouteGroupBuilder MapSessionAdministration(this RouteGroupBuilder tenant)
    {
        tenant.MapGet("/iam/sessions", async (HttpContext http, SessionAdministration handler, bool? mine, Guid? afterId, int? limit, CancellationToken ct) =>
        {
            var size = limit ?? 50;
            var items = await handler.ListAsync(mine ?? true, afterId, size, Current(http), ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<TenantSession>(items, items.Count == size ? items[^1].Id.ToString() : null));
        }).WithName("ListIamSessions").WithTags("IAM");
        tenant.MapPost("/iam/sessions/{sessionId:guid}/revoke", async (HttpContext http, SessionAdministration handler, Guid sessionId, IamReasonRequest body, CancellationToken ct) =>
        {
            var result = await handler.RevokeAsync(sessionId, http.Request.RequireIfMatch(), body.Reason, Current(http), ct).ConfigureAwait(false);
            http.Response.SetETag(result.Version);
            return TypedResults.Ok(result);
        }).WithName("RevokeIamSession").WithTags("IAM").RequireIdempotency("iam.session.revoke").WithEntityVersion(true);

        var policy = tenant.MapGroup("/iam/auth-policy").WithTags("IAM");
        policy.MapGet("", async (HttpContext http, AuthPolicyAdministration handler, CancellationToken ct) =>
        {
            var current = await handler.GetAsync(ct).ConfigureAwait(false);
            http.Response.SetETag(current.Version);
            return TypedResults.Ok(current);
        }).WithName("GetIamAuthPolicy").WithEntityVersion();
        policy.MapGet("/changes", async (AuthPolicyAdministration handler, long? beforeRevision, int? limit, CancellationToken ct) =>
        {
            var size = limit ?? 50;
            var items = await handler.ChangesAsync(beforeRevision, size, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<AuthPolicyChange>(items, items.Count == size ? items[^1].Revision.ToString(System.Globalization.CultureInfo.InvariantCulture) : null));
        }).WithName("ListIamAuthPolicyChanges");
        policy.MapPut("", async (HttpContext http, AuthPolicyAdministration handler, SaveAuthPolicyRequest body, CancellationToken ct) =>
        {
            var result = await handler.SaveAsync(new(http.Request.RequireIfMatch(), body.RequireMfaAdminFinance, body.RequireMfaAllUsers,
                body.StepUpMaxAgeMinutes, body.SessionIdleMinutes, body.SessionAbsoluteHours, body.Reason), Current(http), ct).ConfigureAwait(false);
            http.Response.SetETag(result.Policy.Version);
            return TypedResults.Ok(result);
        }).WithName("SaveIamAuthPolicy").RequireIdempotency("iam.auth_policy.configure").WithEntityVersion(true);
        policy.MapPost("/changes/{changeId:guid}/approve", async (HttpContext http, AuthPolicyAdministration handler, Guid changeId, IamReviewRequest body, CancellationToken ct) =>
        {
            var result = await handler.ApproveAsync(new(changeId, http.Request.RequireIfMatch(), body.Checksum, body.Reason), Current(http), ct).ConfigureAwait(false);
            http.Response.SetETag(result.Policy.Version);
            return TypedResults.Ok(result);
        }).WithName("ApproveIamAuthPolicyChange").RequireIdempotency("iam.auth_policy.approve").WithEntityVersion(true);
        policy.ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(412).ProducesProblem(422).ProducesProblem(428);
        return tenant;
    }
    private static Guid Current(HttpContext http) => http.User.ToAuthenticatedPrincipal().SessionId ?? throw SessionErrors.Required();
}
