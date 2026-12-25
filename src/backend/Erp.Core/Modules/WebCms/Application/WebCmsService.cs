using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.WebCms.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Configuration;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.WebCms.Application;

public interface IWebCmsStore
{
    Task<IReadOnlyList<CmsPageDto>> ListPagesAsync(string? status, int limit, CancellationToken ct);
    Task<CmsPageDto?> GetPageAsync(Guid id, CancellationToken ct);
    Task InsertPageAsync(CmsPageDto page, CancellationToken ct);
    Task UpdatePageAsync(CmsPageDto page, CancellationToken ct);
    Task<IReadOnlyList<RedirectRuleDto>> ListRedirectsAsync(int limit, CancellationToken ct);
    Task InsertRedirectAsync(RedirectRuleDto rule, CancellationToken ct);
    Task<SeoGovernanceDto?> GetSeoGovernanceAsync(CancellationToken ct);
    Task UpsertSeoGovernanceAsync(SeoGovernanceDto gov, CancellationToken ct);
}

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
public sealed class WebCmsService(ITransactionRunner transactions, IWebCmsStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<CmsPageDto>> ListPagesAsync(string? status, int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireTenant(); await permissions.RequireAsync(WebCmsPermissions.PageViewDraft, c).ConfigureAwait(false); return await store.ListPagesAsync(status, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<CmsPageDto> CreateDraftAsync(string slug, string locale, string pageKind, string title, string metaDescription,
        string canonicalUrl, string bodyMarkdown, string? structuredDataJson, CancellationToken ct0)
    {
        if (string.IsNullOrWhiteSpace(slug) || !slug.StartsWith('/')) throw Invalid("slug", "Slug must start with '/'.");
        var normLocale = UiLocales.Normalize(locale);
        if (!UiLocales.IsSupported(normLocale)) throw Invalid("locale", "Unsupported locale.");
        if (pageKind is not ("product" or "module" or "industry" or "docs" or "release_note" or "trust")) throw Invalid("pageKind", "Invalid page kind.");
        if (string.IsNullOrWhiteSpace(canonicalUrl) || (!canonicalUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !canonicalUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
            throw Invalid("canonicalUrl", "Absolute http(s) canonical URL required.");
        var t = Text(title, "title", 200);
        var md = Text(metaDescription, "metaDescription", 320);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(pageKind is "docs" or "release_note" ? WebCmsPermissions.DocsEdit : WebCmsPermissions.PageEdit, ct).ConfigureAwait(false);
            var dto = new CmsPageDto(ids.NewId(), slug.Trim().ToLowerInvariant(), normLocale, pageKind, t, md, canonicalUrl.Trim(), null, bodyMarkdown ?? "", structuredDataJson, false, 1, "draft", scopes.Current.RequiredUser.Value, null, null, null, 1);
            await store.InsertPageAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("web.page.created", "web.cms_page", dto.Id, "WEB-02", dto.Slug), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "web.cms_page", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<CmsPageDto> PublishPageAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(WebCmsPermissions.CmsPublish, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPageAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("cms page"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Content editor cannot self-publish (WEB-02)."));
            var next = cur with { Status = "published", Indexable = true, ApprovedBy = actor, PublishedAt = DateTimeOffset.UtcNow };
            await store.UpdatePageAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetPageAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("web.page.published", "web.cms_page", id, "WEB-02", cur.Slug), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "web.cms_page", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);

    public Task<CmsPageDto> ArchivePageAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(WebCmsPermissions.CmsArchive, ct).ConfigureAwait(false);
            var cur = await store.GetPageAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("cms page"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            var next = cur with { Status = "archived", Indexable = false };
            await store.UpdatePageAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetPageAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("web.page.archived", "web.cms_page", id, "WEB-02", cur.Slug), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "web.cms_page", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);

    public Task<IReadOnlyList<SitemapEntryDto>> GetSitemapAsync(CancellationToken ct)
        => transactions.ReadAsync(async c =>
        {
            RequireTenant();
            await permissions.RequireAsync(WebCmsPermissions.SitemapView, c).ConfigureAwait(false);
            var pages = await store.ListPagesAsync("published", 100, c).ConfigureAwait(false);
            return (IReadOnlyList<SitemapEntryDto>)pages.Where(p => p.Status == "published" && p.Indexable)
                .Select(p => new SitemapEntryDto(p.CanonicalUrl, p.Locale, p.PublishedAt)).ToArray();
        }, ct);

    public Task<IReadOnlyList<RedirectRuleDto>> ListRedirectsAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireTenant(); await permissions.RequireAsync(WebCmsPermissions.RedirectView, c).ConfigureAwait(false); return await store.ListRedirectsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<RedirectRuleDto> CreateRedirectAsync(string sourcePath, string? targetPath, int statusCode, CancellationToken ct0)
    {
        if (statusCode is not (301 or 302 or 410)) throw Invalid("statusCode", "Only 301, 302 or 410 allowed.");
        if (string.IsNullOrWhiteSpace(sourcePath) || !sourcePath.StartsWith('/')) throw Invalid("sourcePath", "Relative path starting with '/' required.");
        if (statusCode != 410 && (string.IsNullOrWhiteSpace(targetPath) || !targetPath.StartsWith('/') || targetPath.StartsWith("//", StringComparison.Ordinal)))
            throw Invalid("targetPath", "Safe relative path required (blocks open-redirect, WEB-05).");
        if (statusCode != 410 && string.Equals(sourcePath.Trim(), targetPath!.Trim(), StringComparison.OrdinalIgnoreCase))
            throw Invalid("targetPath", "Redirect self-loop is forbidden (WEB-05).");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(WebCmsPermissions.RedirectConfigure, ct).ConfigureAwait(false);
            var dto = new RedirectRuleDto(ids.NewId(), sourcePath.Trim(), statusCode == 410 ? null : targetPath!.Trim(), statusCode, true, scopes.Current.RequiredUser.Value, 1);
            await store.InsertRedirectAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("web.redirect.created", "web.redirect", dto.Id, "WEB-05", $"{dto.SourcePath}->{dto.StatusCode}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "web.redirect", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<SeoGovernanceDto?> GetGovernanceAsync(CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireTenant(); await permissions.RequireAsync(WebCmsPermissions.SitemapView, c).ConfigureAwait(false); return await store.GetSeoGovernanceAsync(c).ConfigureAwait(false); }, ct);

    public Task<SeoGovernanceDto> SaveGovernanceAsync(string robotsTxt, IReadOnlyList<string> privatePrefixes, IReadOnlyList<string> allowedParams, bool consentRequired, bool purgeCache, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(WebCmsPermissions.RobotsConfigure, ct).ConfigureAwait(false);
            if (purgeCache) await permissions.RequireAsync(WebCmsPermissions.CachePurge, ct).ConfigureAwait(false);
            var dto = new SeoGovernanceDto(ids.NewId(), Text(robotsTxt, "robotsTxt", 4000), privatePrefixes, allowedParams, consentRequired, purgeCache ? DateTimeOffset.UtcNow : null, scopes.Current.RequiredUser.Value, 1);
            await store.UpsertSeoGovernanceAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("web.governance.saved", "web.seo_governance", dto.Id, "WEB-06", purgeCache ? "purged" : "updated"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "web.seo_governance", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    private void RequireTenant() { _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "web.input.invalid", m));
}
