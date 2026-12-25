using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.WebCms.Contracts;

public sealed record CmsPageDto(Guid Id, string Slug, string Locale, string PageKind, string Title, string MetaDescription,
    string CanonicalUrl, string? OgImageUrl, string BodyMarkdown, string? StructuredDataJson, bool Indexable,
    int RevisionNo, string Status, Guid CreatedBy, Guid? ApprovedBy, DateTimeOffset? PublishedAt, DateTimeOffset? PreviewExpiresAt, long Version);

public sealed record RedirectRuleDto(Guid Id, string SourcePath, string? TargetPath, int StatusCode, bool IsActive, Guid CreatedBy, long Version);

public sealed record SeoGovernanceDto(Guid Id, string RobotsTxt, IReadOnlyList<string> PrivateRoutePrefixes,
    IReadOnlyList<string> AllowedQueryParams, bool AnalyticsConsentRequired, DateTimeOffset? CachePurgedAt, Guid UpdatedBy, long Version);

public sealed record SitemapEntryDto(string CanonicalUrl, string Locale, DateTimeOffset? LastModified);

public static class WebCmsPermissions
{
    public static readonly PermissionKey PageViewDraft = new("web.page.view_draft");
    public static readonly PermissionKey PageEdit = new("web.page.edit");
    public static readonly PermissionKey PagePublish = new("web.page.publish");
    public static readonly PermissionKey CmsRevisionView = new("web.cms.revision.view");
    public static readonly PermissionKey CmsSubmit = new("web.cms.submit");
    public static readonly PermissionKey CmsApprove = new("web.cms.approve");
    public static readonly PermissionKey CmsPublish = new("web.cms.publish");
    public static readonly PermissionKey CmsArchive = new("web.cms.archive");
    public static readonly PermissionKey CmsRollback = new("web.cms.rollback");
    public static readonly PermissionKey PreviewView = new("web.preview.view");
    public static readonly PermissionKey CachePurge = new("web.cache.purge");
    public static readonly PermissionKey RenderView = new("web.render.view");
    public static readonly PermissionKey SeoMetadataView = new("web.seo.metadata.view");
    public static readonly PermissionKey SeoMetadataEdit = new("web.seo.metadata.edit");
    public static readonly PermissionKey RedirectView = new("web.redirect.view");
    public static readonly PermissionKey RedirectConfigure = new("web.redirect.configure");
    public static readonly PermissionKey UrlPolicyConfigure = new("web.url_policy.configure");
    public static readonly PermissionKey SitemapView = new("web.sitemap.view");
    public static readonly PermissionKey RobotsConfigure = new("web.robots.configure");
    public static readonly PermissionKey RouteMatrixConfigure = new("web.route_matrix.configure");
    public static readonly PermissionKey StructuredDataView = new("web.structured_data.view");
    public static readonly PermissionKey StructuredDataEdit = new("web.structured_data.edit");
    public static readonly PermissionKey PerfView = new("web.perf.view");
    public static readonly PermissionKey DocsView = new("web.docs.view");
    public static readonly PermissionKey DocsEdit = new("web.docs.edit");
    public static readonly PermissionKey DocsPublish = new("web.docs.publish");
    public static readonly PermissionKey AnalyticsView = new("web.analytics.view");
    public static readonly PermissionKey AnalyticsConfigure = new("web.analytics.configure");
    public static readonly PermissionKey ConsentConfigure = new("web.consent.configure");
}

public sealed class WebCmsPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(WebCmsPermissions.PageViewDraft, "WEB-01", "Xem bản nháp trang công khai", false),
        new(WebCmsPermissions.PageEdit, "WEB-01", "Biên tập trang công khai", false),
        new(WebCmsPermissions.PagePublish, "WEB-01", "Xuất bản trang công khai", true),
        new(WebCmsPermissions.CmsRevisionView, "WEB-02", "Xem lịch sử phiên bản CMS", false),
        new(WebCmsPermissions.CmsSubmit, "WEB-02", "Gửi duyệt nội dung CMS", false),
        new(WebCmsPermissions.CmsApprove, "WEB-02", "Duyệt độc lập nội dung CMS", true),
        new(WebCmsPermissions.CmsPublish, "WEB-02", "Xuất bản phiên bản CMS đã duyệt", true),
        new(WebCmsPermissions.CmsArchive, "WEB-02", "Lưu trữ / gỡ xuất bản nội dung CMS", true),
        new(WebCmsPermissions.CmsRollback, "WEB-02", "Khôi phục phiên bản CMS trước đó", true),
        new(WebCmsPermissions.PreviewView, "WEB-02", "Xem trước nội dung CMS có bảo vệ (noindex)", false),
        new(WebCmsPermissions.CachePurge, "WEB-03", "Xóa cache công khai sau khi gỡ xuất bản", true),
        new(WebCmsPermissions.RenderView, "WEB-03", "Xem trạng thái render SSR/SSG/ISR", false),
        new(WebCmsPermissions.SeoMetadataView, "WEB-04", "Xem metadata SEO / OpenGraph", false),
        new(WebCmsPermissions.SeoMetadataEdit, "WEB-04", "Chỉnh sửa metadata SEO / OpenGraph", false),
        new(WebCmsPermissions.RedirectView, "WEB-05", "Xem quy tắc redirect / 410", false),
        new(WebCmsPermissions.RedirectConfigure, "WEB-05", "Cấu hình redirect / 410 (chặn open-redirect)", true),
        new(WebCmsPermissions.UrlPolicyConfigure, "WEB-05", "Cấu hình allowlist query parameter URL", true),
        new(WebCmsPermissions.SitemapView, "WEB-06", "Xem sitemap canonical công khai", false),
        new(WebCmsPermissions.RobotsConfigure, "WEB-06", "Cấu hình robots.txt", true),
        new(WebCmsPermissions.RouteMatrixConfigure, "WEB-06", "Cấu hình ma trận route public/private", true),
        new(WebCmsPermissions.StructuredDataView, "WEB-08", "Xem structured data JSON-LD", false),
        new(WebCmsPermissions.StructuredDataEdit, "WEB-08", "Chỉnh sửa structured data JSON-LD hợp lệ", false),
        new(WebCmsPermissions.PerfView, "WEB-09", "Xem số đo CWV / RUM website công khai", false),
        new(WebCmsPermissions.DocsView, "WEB-10", "Xem tài liệu / release notes / trust center", false),
        new(WebCmsPermissions.DocsEdit, "WEB-10", "Biên tập tài liệu / release notes công khai", false),
        new(WebCmsPermissions.DocsPublish, "WEB-10", "Xuất bản tài liệu / release notes công khai", true),
        new(WebCmsPermissions.AnalyticsView, "WEB-12", "Xem báo cáo SEO / analytics có consent", false),
        new(WebCmsPermissions.AnalyticsConfigure, "WEB-12", "Cấu hình SEO / analytics không PII", true),
        new(WebCmsPermissions.ConsentConfigure, "WEB-12", "Cấu hình yêu cầu consent theo dõi (GRC-09)", true),
    ];
    public IEnumerable<SodRule> SodRules => [];
}
