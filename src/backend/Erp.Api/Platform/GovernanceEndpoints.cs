using Erp.Api.Http;
using Erp.Api.Security;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Identity;

namespace Erp.Api.Platform;

public sealed record CreateDataScopeRequest(Guid MembershipId, string ScopeKind, Guid? OrgUnitId, Guid? WarehouseId, string Reason);
public sealed record SaveFieldMaskingRequest(string MaskStrategy, string Reason);
public sealed record SaveSodRuleRequest(string Enforcement, bool Enabled, string Reason);
public sealed record CreateSodExceptionRequest(string RuleId, Guid MembershipId, Guid? CompanyId, string CompensatingControl, string Reason, DateTimeOffset? EffectiveFrom, int DurationDays);

[Capability("IAM-04")]
[Capability("IAM-05")]
[Capability("IAM-06")]
[Capability("GRC-02")]
public static class GovernanceEndpoints
{
    public static RouteGroupBuilder MapTenantGovernance(this RouteGroupBuilder tenant)
    {
        tenant.MapGet("/iam/field-policies", async (FieldMaskingAdministration h, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(ct).ConfigureAwait(false) })).WithName("ListFieldPolicies").WithTags("IAM");
        tenant.MapPut("/iam/field-policies/{fieldKey}", async (HttpContext http, FieldMaskingAdministration h, string fieldKey, SaveFieldMaskingRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveAsync(new(fieldKey, b.MaskStrategy, http.Request.RequireIfMatch(), b.Reason), CurrentSession(http), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("SaveFieldPolicy").WithTags("IAM").RequireIdempotency("iam.field_policy.configure").WithEntityVersion(true);

        tenant.MapGet("/iam/sod-rules", async (SodRuleAdministration h, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListRulesAsync(ct).ConfigureAwait(false) })).WithName("ListSodRules").WithTags("IAM");
        tenant.MapPut("/iam/sod-rules/{ruleId}", async (HttpContext http, SodRuleAdministration h, string ruleId, SaveSodRuleRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveRuleAsync(new(ruleId, b.Enforcement, b.Enabled, http.Request.RequireIfMatch(), b.Reason), CurrentSession(http), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("SaveSodRule").WithTags("IAM").RequireIdempotency("iam.sod_rule.configure").WithEntityVersion(true);

        var exc = tenant.MapGroup("/governance/sod-exceptions").WithTags("Governance");
        exc.MapGet("", async (SodExceptionAdministration h, Guid? afterId, int? limit, CancellationToken ct) =>
        {
            var s = limit ?? 50;
            var items = await h.ListAsync(afterId, s, ct).ConfigureAwait(false);
            return TypedResults.Ok(new IamPage<SodExceptionRecord>(items, items.Count == s ? items[^1].Id.ToString() : null));
        }).WithName("ListSodExceptions");
        exc.MapPost("", async (HttpContext http, SodExceptionAdministration h, CreateSodExceptionRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateAsync(new(b.RuleId, b.MembershipId, b.CompanyId, b.CompensatingControl, b.Reason, b.EffectiveFrom, b.DurationDays), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateSodException").RequireIdempotency("grc.sod_exception.create").WithEntityVersion();
        foreach (var act in new[] { "approve", "revoke" })
        {
            exc.MapPost("/{exceptionId:guid}/" + act, async (HttpContext http, SodExceptionAdministration h, Guid exceptionId, IamReviewRequest b, CancellationToken ct) =>
            {
                var r = await h.ReviewAsync(new(exceptionId, http.Request.RequireIfMatch(), b.Checksum, b.Reason), act == "revoke", CurrentSession(http), ct).ConfigureAwait(false);
                http.Response.SetETag(r.Version);
                return TypedResults.Ok(r);
            }).WithName("SodException" + act).RequireIdempotency("grc.sod_exception." + act).WithEntityVersion(true);
        }
        return tenant;
    }

    public static RouteGroupBuilder MapCompanyGovernance(this RouteGroupBuilder company)
    {
        var grp = company.MapGroup("/iam/scopes").WithTags("IAM");
        grp.MapGet("", async (DataScopeAdministration h, Guid? membershipId, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListAsync(membershipId, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListDataScopes");
        grp.MapPost("", async (HttpContext http, DataScopeAdministration h, CreateDataScopeRequest b, CancellationToken ct) =>
        {
            var r = await h.GrantAsync(new(b.MembershipId, b.ScopeKind, b.OrgUnitId, b.WarehouseId, b.Reason), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateDataScope").RequireIdempotency("iam.scope.create").WithEntityVersion();
        grp.MapPost("/{scopeId:guid}/revoke", async (HttpContext http, DataScopeAdministration h, Guid scopeId, IamReasonRequest b, CancellationToken ct) =>
        {
            var r = await h.RevokeAsync(scopeId, http.Request.RequireIfMatch(), b.Reason, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("RevokeDataScope").RequireIdempotency("iam.scope.revoke").WithEntityVersion(true);
        return company;
    }

    private static Guid CurrentSession(HttpContext http) => http.User.ToAuthenticatedPrincipal().SessionId ?? throw SessionErrors.Required();
}
