using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Platform;

public sealed record SaveRoleRequest(string Code, string Name, IReadOnlyList<string> Permissions, string Reason);
public sealed record IamReviewRequest(string Checksum, string Reason);
public sealed record IamReasonRequest(string Reason);
public sealed record AssignRoleRequest(Guid MembershipId, long MembershipVersion, Guid RoleId, long RolePolicyVersion, Guid? CompanyId, DateTimeOffset? EffectiveFrom, DateTimeOffset? EffectiveTo, string Reason);
public sealed record IamPage<T>(IReadOnlyList<T> Items, string? NextCursor);

[Capability("IAM-02")]
[Capability("IAM-03")]
[Capability("IAM-06")]
public static class IamEndpoints
{
    public static RouteGroupBuilder MapIamAdministration(this RouteGroupBuilder tenant)
    {
        var iam = tenant.MapGroup("/iam").WithTags("IAM");
        iam.MapGet("/permission-catalog", async (IamAdministration handler, CancellationToken ct) =>
            TypedResults.Ok((await handler.CatalogAsync(ct).ConfigureAwait(false)).Select(item => new
            {
                key = item.Key.Value,
                item.CapabilityId,
                item.Description,
                sensitive = IamIntegrity.IsSensitive(item),
            }))).WithName("IamPermissionCatalog");
        iam.MapGet("/roles", async (IamAdministration handler, string? afterCode, int? limit, CancellationToken ct) =>
        {
            var size = limit ?? 50;
            var items = await handler.RolesAsync(afterCode, size, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<IamRole>(items, items.Count == size ? items[^1].Code : null));
        }).WithName("ListIamRoles");
        iam.MapGet("/roles/{roleId:guid}", async (HttpContext http, IamAdministration handler, Guid roleId, CancellationToken ct) =>
        {
            var role = await handler.RoleAsync(roleId, ct).ConfigureAwait(false);
            http.Response.SetETag(role.Version);
            return TypedResults.Ok(role);
        }).WithName("GetIamRole").WithEntityVersion();
        iam.MapGet("/roles/{roleId:guid}/changes", async (IamAdministration handler, Guid roleId, long? beforeRevision, int? limit, CancellationToken ct) =>
        {
            var size = limit ?? 50;
            var changes = await handler.RoleChangesAsync(roleId, beforeRevision, size, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<IamRoleChange>(changes, changes.Count == size ? changes[^1].Revision.ToString(System.Globalization.CultureInfo.InvariantCulture) : null));
        }).WithName("ListIamRoleChanges");
        iam.MapPost("/roles", async (HttpContext http, IamAdministration handler, SaveRoleRequest body, CancellationToken ct) =>
        {
            var result = await handler.SaveRoleAsync(new(null, null, body.Code, body.Name, body.Permissions, body.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(result.Role.Version);
            return TypedResults.Created($"{http.Request.Path}/{result.Role.Id:D}", result);
        }).WithName("CreateIamRole").RequireIdempotency("iam.role.create").WithEntityVersion();
        iam.MapPut("/roles/{roleId:guid}", async (HttpContext http, IamAdministration handler, Guid roleId, SaveRoleRequest body, CancellationToken ct) =>
        {
            var result = await handler.SaveRoleAsync(new(roleId, http.Request.RequireIfMatch(), body.Code, body.Name, body.Permissions, body.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(result.Role.Version);
            return TypedResults.Ok(result);
        }).WithName("UpdateIamRole").RequireIdempotency("iam.role.edit").WithEntityVersion(true);
        iam.MapPost("/roles/{roleId:guid}/changes/{changeId:guid}/approve", async (HttpContext http, IamAdministration handler, Guid roleId, Guid changeId, IamReviewRequest body, CancellationToken ct) =>
        {
            var result = await handler.ApproveRoleAsync(roleId, new(changeId, http.Request.RequireIfMatch(), body.Checksum, body.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(result.Role.Version);
            return TypedResults.Ok(result);
        }).WithName("ApproveIamRoleChange").RequireIdempotency("iam.role.approve").WithEntityVersion(true);
        iam.MapPost("/roles/{roleId:guid}/retire", async (HttpContext http, IamAdministration handler, Guid roleId, IamReasonRequest body, CancellationToken ct) =>
        {
            var result = await handler.RetireRoleAsync(roleId, http.Request.RequireIfMatch(), body.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(result.Version);
            return TypedResults.Ok(result);
        }).WithName("RetireIamRole").RequireIdempotency("iam.role.retire").WithEntityVersion(true);
        iam.MapGet("/members", async (IamAdministration handler, Guid? afterId, int? limit, CancellationToken ct) =>
        {
            var size = limit ?? 50;
            var items = await handler.MembersAsync(afterId, size, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<IamMember>(items, items.Count == size ? items[^1].Id.ToString() : null));
        }).WithName("IamMemberLookup");
        iam.MapGet("/members/{membershipId:guid}", async (HttpContext http, IamAdministration handler, Guid membershipId, CancellationToken ct) =>
        {
            var result = await handler.MemberAsync(membershipId, ct).ConfigureAwait(false);
            http.Response.SetETag(result.Version);
            return TypedResults.Ok(result);
        }).WithName("GetIamMember").WithEntityVersion();
        foreach (var action in new[] { "lock", "end" })
        {
            iam.MapPost("/members/{membershipId:guid}/" + action, async (HttpContext http, IamAdministration handler, Guid membershipId, IamReasonRequest body, CancellationToken ct) =>
            {
                var result = await handler.ChangeMemberStateAsync(membershipId, http.Request.RequireIfMatch(), action == "end", body.Reason, ct).ConfigureAwait(false);
                http.Response.SetETag(result.Version);
                return TypedResults.Ok(result);
            }).WithName("IamMember" + action).RequireIdempotency("iam.membership." + action).WithEntityVersion(true);
        }
        iam.MapGet("/grants", async (IamAdministration handler, Guid? afterId, int? limit, CancellationToken ct) =>
        {
            var size = limit ?? 50;
            var items = await handler.GrantsAsync(afterId, size, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<IamGrant>(items, items.Count == size ? items[^1].Id.ToString() : null));
        }).WithName("ListIamGrants");
        iam.MapPost("/grants", async (HttpContext http, IamAdministration handler, AssignRoleRequest body, CancellationToken ct) =>
        {
            var result = await handler.ProposeGrantAsync(new(body.MembershipId, body.MembershipVersion, body.RoleId, body.RolePolicyVersion, body.CompanyId, body.EffectiveFrom, body.EffectiveTo, body.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(result.Version);
            return TypedResults.Created($"{http.Request.Path}/{result.Id:D}", result);
        }).WithName("AssignIamRole").RequireIdempotency("iam.grant.assign").WithEntityVersion();
        iam.MapGet("/grants/{grantId:guid}", async (HttpContext http, IamAdministration handler, Guid grantId, CancellationToken ct) =>
        {
            var result = await handler.GrantAsync(grantId, ct).ConfigureAwait(false);
            http.Response.SetETag(result.Version);
            return TypedResults.Ok(result);
        }).WithName("GetIamGrant").WithEntityVersion();
        foreach (var action in new[] { "approve", "revoke" })
        {
            iam.MapPost("/grants/{grantId:guid}/" + action, async (HttpContext http, IamAdministration handler, Guid grantId, IamReviewRequest body, CancellationToken ct) =>
            {
                var result = await handler.ReviewGrantAsync(new(grantId, http.Request.RequireIfMatch(), body.Checksum, body.Reason), action == "revoke", ct).ConfigureAwait(false);
                http.Response.SetETag(result.Version);
                return TypedResults.Ok(result);
            }).WithName("IamGrant" + action).RequireIdempotency("iam.grant." + action).WithEntityVersion(true);
        }
        iam.ProducesProblem(401).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(412).ProducesProblem(422).ProducesProblem(428);
        return tenant;
    }
}
