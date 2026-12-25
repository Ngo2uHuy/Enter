using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.WebCms.Application;
using Erp.Core.Modules.WebCms.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.WebCms;

public sealed class WebCmsStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IWebCmsStore
{
    private const string PageSel = "SELECT id,slug,locale,page_kind,title,meta_description,canonical_url,og_image_url,body_markdown,structured_data_json::text,indexable,revision_no,status,created_by,approved_by,published_at,preview_expires_at,row_version FROM web.cms_page WHERE tenant_id=@tenant ";

    public async Task<IReadOnlyList<CmsPageDto>> ListPagesAsync(string? status, int limit, CancellationToken ct)
        => await db.QueryAsync(PageSel + "AND (@st::text IS NULL OR status=@st) ORDER BY created_at DESC LIMIT @lim", ReadPage, ct, T(SqlParam.Text("st", status), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CmsPageDto?> GetPageAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(PageSel + "AND id=@id", ReadPage, ct, T(new SqlParam("id", id)));
    public Task InsertPageAsync(CmsPageDto p, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO web.cms_page (tenant_id,id,slug,locale,page_kind,title,meta_description,canonical_url,og_image_url,body_markdown,structured_data_json,indexable,revision_no,status,created_by) VALUES (@tenant,@id,@slug,@loc,@kind,@title,@md,@can,@og,@body,@sd::jsonb,@idx,@rev,@st,@by)",
            ct, T(new SqlParam("id", p.Id), new SqlParam("slug", p.Slug), new SqlParam("loc", p.Locale), new SqlParam("kind", p.PageKind), new SqlParam("title", p.Title), new SqlParam("md", p.MetaDescription), new SqlParam("can", p.CanonicalUrl), SqlParam.Text("og", p.OgImageUrl), new SqlParam("body", p.BodyMarkdown), SqlParam.Text("sd", p.StructuredDataJson), new SqlParam("idx", p.Indexable), new SqlParam("rev", p.RevisionNo), new SqlParam("st", p.Status), new SqlParam("by", p.CreatedBy)));
    public async Task UpdatePageAsync(CmsPageDto p, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE web.cms_page SET status=@st,indexable=@idx,approved_by=COALESCE(@ab,approved_by),published_at=COALESCE(@pa,published_at),row_version=row_version+1 WHERE tenant_id=@tenant AND id=@id AND row_version=@ver",
            ct, T(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("st", p.Status), new SqlParam("idx", p.Indexable), SqlParam.Uuid("ab", p.ApprovedBy), p.PublishedAt is { } pa ? new SqlParam("pa", pa, NpgsqlDbType.TimestampTz) : new SqlParam("pa", DBNull.Value, NpgsqlDbType.TimestampTz))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<RedirectRuleDto>> ListRedirectsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,source_path,target_path,status_code,is_active,created_by,row_version FROM web.redirect_rule WHERE tenant_id=@tenant ORDER BY created_at DESC LIMIT @lim",
            r => new RedirectRuleDto(r.GetGuid(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2), r.GetInt32(3), r.GetBoolean(4), r.GetGuid(5), r.GetInt64(6)), ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertRedirectAsync(RedirectRuleDto r, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO web.redirect_rule (tenant_id,id,source_path,target_path,status_code,is_active,created_by) VALUES (@tenant,@id,@src,@tgt,@code,@act,@by)",
            ct, T(new SqlParam("id", r.Id), new SqlParam("src", r.SourcePath), SqlParam.Text("tgt", r.TargetPath), new SqlParam("code", r.StatusCode), new SqlParam("act", r.IsActive), new SqlParam("by", r.CreatedBy)));

    public Task<SeoGovernanceDto?> GetSeoGovernanceAsync(CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,robots_txt,private_route_prefixes,allowed_query_params,analytics_consent_required,cache_purged_at,updated_by,row_version FROM web.seo_governance WHERE tenant_id=@tenant",
            r => new SeoGovernanceDto(r.GetGuid(0), r.GetString(1), r.GetFieldValue<string[]>(2), r.GetFieldValue<string[]>(3), r.GetBoolean(4), r.IsDBNull(5) ? null : r.GetFieldValue<DateTimeOffset>(5), r.GetGuid(6), r.GetInt64(7)), ct, T());
    public Task UpsertSeoGovernanceAsync(SeoGovernanceDto g, CancellationToken ct)
        => db.ExecuteAsync("""
            INSERT INTO web.seo_governance (tenant_id,id,robots_txt,private_route_prefixes,allowed_query_params,analytics_consent_required,cache_purged_at,updated_by)
            VALUES (@tenant,@id,@rob,@priv,@allow,@cons,@purge,@by)
            ON CONFLICT (tenant_id) DO UPDATE
            SET robots_txt=EXCLUDED.robots_txt,private_route_prefixes=EXCLUDED.private_route_prefixes,allowed_query_params=EXCLUDED.allowed_query_params,analytics_consent_required=EXCLUDED.analytics_consent_required,cache_purged_at=COALESCE(EXCLUDED.cache_purged_at,web.seo_governance.cache_purged_at),updated_by=EXCLUDED.updated_by,updated_at=now(),row_version=web.seo_governance.row_version+1
            """, ct, T(new SqlParam("id", g.Id), new SqlParam("rob", g.RobotsTxt), new SqlParam("priv", g.PrivateRoutePrefixes.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Text),
                new SqlParam("allow", g.AllowedQueryParams.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Text), new SqlParam("cons", g.AnalyticsConsentRequired),
                g.CachePurgedAt is { } cp ? new SqlParam("purge", cp, NpgsqlDbType.TimestampTz) : new SqlParam("purge", DBNull.Value, NpgsqlDbType.TimestampTz), new SqlParam("by", g.UpdatedBy)));

    private SqlParam[] T(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    private static CmsPageDto ReadPage(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6), r.IsDBNull(7) ? null : r.GetString(7), r.GetString(8), r.IsDBNull(9) ? null : r.GetString(9), r.GetBoolean(10), r.GetInt32(11), r.GetString(12), r.GetGuid(13), r.GetNullableGuid(14), r.IsDBNull(15) ? null : r.GetFieldValue<DateTimeOffset>(15), r.IsDBNull(16) ? null : r.GetFieldValue<DateTimeOffset>(16), r.GetInt64(17));
}

public static class WebCmsInfrastructureModule
{
    public static IServiceCollection AddWebCmsModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, WebCmsPermissionModule>();
        services.AddScoped<IWebCmsStore, WebCmsStore>();
        services.AddScoped<WebCmsService>();
        return services;
    }
}
