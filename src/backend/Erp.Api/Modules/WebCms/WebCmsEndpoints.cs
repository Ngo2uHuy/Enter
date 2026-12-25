using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.WebCms.Application;

namespace Erp.Api.Modules.WebCms;

public sealed record CreateCmsPageRequest(string Slug, string Locale, string PageKind, string Title, string MetaDescription, string CanonicalUrl, string BodyMarkdown, string? StructuredDataJson);
public sealed record CreateRedirectRuleRequest(string SourcePath, string? TargetPath, int StatusCode);
public sealed record SaveSeoGovernanceRequest(string RobotsTxt, IReadOnlyList<string> PrivateRoutePrefixes, IReadOnlyList<string> AllowedQueryParams, bool AnalyticsConsentRequired, bool PurgeCache);

[Capability("WEB-01")]
[Capability("WEB-02")]
[Capability("WEB-03")]
[Capability("WEB-04")]
[Capability("WEB-05")]
[Capability("WEB-06")]
[Capability("WEB-08")]
[Capability("WEB-09")]
[Capability("WEB-10")]
[Capability("WEB-12")]
public static class WebCmsEndpoints
{
    public static RouteGroupBuilder MapTenantWebCms(this RouteGroupBuilder tenant)
    {
        var g = tenant.MapGroup("/web").WithTags("WebCMS");
        g.MapGet("/pages", async (WebCmsService h, string? status, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPagesAsync(status, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListWebPages");
        g.MapPost("/pages", async (HttpContext http, WebCmsService h, CreateCmsPageRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateDraftAsync(b.Slug, b.Locale, b.PageKind, b.Title, b.MetaDescription, b.CanonicalUrl, b.BodyMarkdown, b.StructuredDataJson, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateWebPage").RequireIdempotency("web.page.create").WithEntityVersion();
        g.MapPost("/pages/{id:guid}/publish", async (HttpContext http, WebCmsService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.PublishPageAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("PublishWebPage").RequireIdempotency("web.page.publish").WithEntityVersion(true);
        g.MapPost("/pages/{id:guid}/archive", async (HttpContext http, WebCmsService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ArchivePageAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ArchiveWebPage").RequireIdempotency("web.page.archive").WithEntityVersion(true);

        g.MapGet("/sitemap", async (WebCmsService h, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.GetSitemapAsync(ct).ConfigureAwait(false) })).WithName("GetWebSitemap");
        g.MapGet("/redirects", async (WebCmsService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListRedirectsAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListWebRedirects");
        g.MapPost("/redirects", async (HttpContext http, WebCmsService h, CreateRedirectRuleRequest b, CancellationToken ct) =>
        {
            var r = await h.CreateRedirectAsync(b.SourcePath, b.TargetPath, b.StatusCode, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateWebRedirect").RequireIdempotency("web.redirect.create").WithEntityVersion();

        g.MapGet("/governance", async (WebCmsService h, CancellationToken ct) =>
            TypedResults.Ok(await h.GetGovernanceAsync(ct).ConfigureAwait(false))).WithName("GetWebSeoGovernance");
        g.MapPost("/governance", async (HttpContext http, WebCmsService h, SaveSeoGovernanceRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveGovernanceAsync(b.RobotsTxt, b.PrivateRoutePrefixes, b.AllowedQueryParams, b.AnalyticsConsentRequired, b.PurgeCache, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("SaveWebSeoGovernance").RequireIdempotency("web.governance.save").WithEntityVersion();
        return tenant;
    }
}
