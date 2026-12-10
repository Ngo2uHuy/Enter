using Erp.Api.Http;
using Erp.Api.Security;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Platform;

public sealed record CreateInvitationRequest(string RecipientEmail, string? RecipientDisplayName, Guid? TargetMembershipId,
    long? TargetMembershipVersion, Guid? InitialRoleId, long? InitialRolePolicyVersion, Guid? InitialCompanyId,
    DateTimeOffset? EffectiveFrom, DateTimeOffset? EffectiveTo, int? ExpiresInHours, string Reason);

public sealed record InvitationTokenRequest(string Token);

[Capability("IAM-02")]
[Capability("IAM-03")]
[Capability("IAM-06")]
[Capability("FND-05")]
public static class InvitationEndpoints
{
    public static RouteGroupBuilder MapInvitationAdministration(this RouteGroupBuilder tenant)
    {
        var group = tenant.MapGroup("/iam/invitations").WithTags("IAM");
        group.MapGet("", async (InvitationAdministration handler, Guid? afterId, int? limit, CancellationToken ct) =>
        {
            var size = limit ?? 50;
            var items = await handler.ListAsync(afterId, size, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<IamInvitation>(items, items.Count == size ? items[^1].Id.ToString() : null));
        }).WithName("ListIamInvitations");
        group.MapGet("/{invitationId:guid}", async (HttpContext http, InvitationAdministration handler, Guid invitationId, CancellationToken ct) =>
        {
            var item = await handler.GetAsync(invitationId, ct).ConfigureAwait(false);
            http.Response.SetETag(item.Version);
            return TypedResults.Ok(item);
        }).WithName("GetIamInvitation").WithEntityVersion();
        group.MapPost("", async (HttpContext http, InvitationAdministration handler, CreateInvitationRequest body, CancellationToken ct) =>
        {
            var result = await handler.CreateAsync(new(body.RecipientEmail, body.RecipientDisplayName, body.TargetMembershipId,
                body.TargetMembershipVersion, body.InitialRoleId, body.InitialRolePolicyVersion, body.InitialCompanyId,
                body.EffectiveFrom, body.EffectiveTo, body.ExpiresInHours, body.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(result.Invitation.Version);
            return TypedResults.Created($"{http.Request.Path}/{result.Invitation.Id:D}", result);
        }).WithName("CreateIamInvitation").RequireIdempotency("iam.invitation.create").WithEntityVersion();
        group.MapPost("/{invitationId:guid}/revoke", async (HttpContext http, InvitationAdministration handler, Guid invitationId, IamReviewRequest body, CancellationToken ct) =>
        {
            var result = await handler.RevokeAsync(new(invitationId, http.Request.RequireIfMatch(), body.Checksum, body.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(result.Version);
            return TypedResults.Ok(result);
        }).WithName("RevokeIamInvitation").RequireIdempotency("iam.invitation.revoke").WithEntityVersion(true);
        group.ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(412).ProducesProblem(422).ProducesProblem(428);
        return tenant;
    }

    public static IEndpointRouteBuilder MapBffInvitationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/bff/invitations").RequireAuthorization().WithTags("BFF");
        group.MapPost("/preview", async (HttpContext http, InvitationAcceptance handler, InvitationTokenRequest body, CancellationToken ct) =>
            TypedResults.Ok(await handler.PreviewAsync(http.User.ToAuthenticatedPrincipal(), body.Token, http.GetCorrelationId(), ct).ConfigureAwait(false)))
            .WithName("PreviewBffInvitation")
            .ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(422);
        group.MapPost("/accept", async (HttpContext http, InvitationAcceptance handler, InvitationTokenRequest body, CancellationToken ct) =>
            TypedResults.Ok(await handler.AcceptAsync(http.User.ToAuthenticatedPrincipal(), body.Token, http.GetCorrelationId(), ct).ConfigureAwait(false)))
            .WithName("AcceptBffInvitation")
            .ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(422);
        return app;
    }
}
