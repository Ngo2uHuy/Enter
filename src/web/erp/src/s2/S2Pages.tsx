import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { companyBasePath, tenantBasePath } from '@erp/api-client';
import { DocumentFrame, EmptyState, ErrorState, LoadingState, PermissionDeniedState, formatDate, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { navDomains, routesForDomain } from '../shell/moduleDomains';
import { routeRegistry } from '../routes/registry';
import { SectionCard } from '../operations/uiHelpers';
import { CHART_COLORS, DonutChart, HorizontalProgressBars, VerticalBarChart } from '../operations/DashboardCharts';
import { getWebSeoGovernance, listActivities, listContacts, listDashboards, listInsuranceDeclarations, listLeads, listOpportunities, listSavedReports, listWebPages, listWebRedirects } from './api';

export function CrmLeadsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('crm', 'leads'), queryFn: ({ signal }) => listLeads(base, signal), enabled: scope.can('crm.lead.view') });
  if (!scope.can('crm.lead.view')) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('s2.crmLeadsTitle')} status="active" subtitle={t('s2.crmLeadsDesc')}>
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => (
          <div key={x.id} className="flex flex-wrap items-center justify-between gap-2 p-4 text-sm">
            <div><span className="font-medium">{x.leadCode} — {x.fullName}</span> <span className="text-xs text-fg-muted">({x.sourceChannel})</span></div>
            <span className="rounded-control bg-muted px-2 py-1 text-xs">{x.status}</span>
          </div>
        ))}</div> : <EmptyState title={t('s2.empty')} />}
    </DocumentFrame>
  );
}

export function CrmContactsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('crm', 'contacts'), queryFn: ({ signal }) => listContacts(base, signal), enabled: scope.can('crm.contact.view') });
  if (!scope.can('crm.contact.view')) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('s2.crmContactsTitle')} status="active" subtitle={t('s2.crmContactsDesc')}>
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => (
          <div key={x.id} className="flex flex-wrap items-center justify-between gap-2 p-4 text-sm">
            <span className="font-medium">{x.fullName}</span>
            <span className="text-xs text-fg-muted">{x.optOut ? 'opt-out' : x.marketingConsent ? 'consent' : 'none'}</span>
          </div>
        ))}</div> : <EmptyState title={t('s2.empty')} />}
    </DocumentFrame>
  );
}

export function CrmOpportunitiesPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('crm', 'opps'), queryFn: ({ signal }) => listOpportunities(base, signal), enabled: scope.can('crm.opportunity.view') });
  if (!scope.can('crm.opportunity.view')) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('s2.crmOppsTitle')} status="active" subtitle={t('s2.crmOppsDesc')}>
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => (
          <div key={x.id} className="flex flex-wrap items-center justify-between gap-2 p-4 text-sm">
            <div><span className="font-medium">{x.oppCode} — {x.title}</span> <span className="text-xs text-fg-muted">({x.stage} · {x.probabilityPct}%)</span></div>
            <span className="font-mono text-xs tabular-nums">{formatDecimal(x.expectedAmount, { locale: i18n.language })} {x.currencyCode}</span>
          </div>
        ))}</div> : <EmptyState title={t('s2.empty')} />}
    </DocumentFrame>
  );
}

export function CrmActivitiesPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('crm', 'acts'), queryFn: ({ signal }) => listActivities(base, signal), enabled: scope.can('crm.activity.view') });
  if (!scope.can('crm.activity.view')) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('s2.crmActsTitle')} status="active" subtitle={t('s2.crmActsDesc')}>
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => (
          <div key={x.id} className="flex flex-wrap items-center justify-between gap-2 p-4 text-sm">
            <div><span className="font-medium">{x.title}</span> <span className="text-xs text-fg-muted">({x.activityType} · {x.timezone})</span></div>
            <span className="text-xs text-fg-muted">{formatDate(x.dueAt, { locale: i18n.language, withTime: true })}</span>
          </div>
        ))}</div> : <EmptyState title={t('s2.empty')} />}
    </DocumentFrame>
  );
}

export function PayrollInsurancePage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('pay', 'insurance'), queryFn: ({ signal }) => listInsuranceDeclarations(base, signal), enabled: scope.can('pay.insurance.view') });
  if (!scope.can('pay.insurance.view')) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('s2.payInsuranceTitle')} status="active" subtitle={t('s2.payInsuranceDesc')}>
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => (
          <div key={x.id} className="flex flex-wrap items-center justify-between gap-2 p-4 text-sm">
            <div><span className="font-medium">{x.periodYm} · {x.employeeExternalRef}</span> <span className="text-xs text-fg-muted">({x.declarationType} · {x.maskedNationalId})</span></div>
            <span className="font-mono text-xs tabular-nums">BHXH {formatDecimal(x.bhxhAmount, { locale: i18n.language })} · {x.status}</span>
          </div>
        ))}</div> : <EmptyState title={t('s2.empty')} />}
    </DocumentFrame>
  );
}

export function AnalyticsReportsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('bia', 'reports'), queryFn: ({ signal }) => listSavedReports(base, signal), enabled: scope.can('bia.report.view') });
  if (!scope.can('bia.report.view')) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('s2.biaReportsTitle')} status="active" subtitle={t('s2.biaReportsDesc')}>
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => (
          <div key={x.id} className="flex flex-wrap items-center justify-between gap-2 p-4 text-sm">
            <span className="font-medium">{x.code} — {x.name}</span>
            <span className="text-xs text-fg-muted">{x.sourceModule} · {x.asOfMode}</span>
          </div>
        ))}</div> : <EmptyState title={t('s2.empty')} />}
    </DocumentFrame>
  );
}

async function fetchListCount(url: string, signal: AbortSignal): Promise<number> {
  try {
    const res = await apiFetch<{ items?: unknown[] } | unknown[]>(url, { signal });
    if (Array.isArray(res.data)) return res.data.length;
    return Array.isArray(res.data?.items) ? res.data.items.length : 0;
  } catch {
    return 0;
  }
}

const DOMAIN_LABELS: Record<string, string> = {
  home: 'Trang chủ',
  setup: 'Thiết lập',
  sales: 'Bán hàng & CRM',
  purchasing: 'Mua hàng & SCM',
  inventory: 'Quản trị kho',
  manufacturing: 'Sản xuất',
  quality: 'Chất lượng (QMS)',
  mgmtAccounting: 'Kế toán quản trị',
  hrmPayroll: 'Nhân sự - Lương',
  taxAccounting: 'Kế toán thuế',
  reports: 'Báo cáo BI',
  developer: 'Nhà phát triển & MCP',
};

export function AnalyticsDashboardsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const canView = scope.can('bia.dashboard.view');

  const q = useQuery({ queryKey: scope.key('bia', 'dashboards'), queryFn: ({ signal }) => listDashboards(base, signal), enabled: canView });
  const metricsQ = useQuery({
    queryKey: scope.key('bia', 'live-metrics'),
    enabled: canView,
    queryFn: async ({ signal }) => {
      const [so, po, ar, ap, boms, plans, complaints, leaves] = await Promise.all([
        fetchListCount(`${base}/sales/orders?limit=50`, signal),
        fetchListCount(`${base}/purchasing/orders?limit=50`, signal),
        fetchListCount(`${base}/receivables/invoices?limit=50`, signal),
        fetchListCount(`${base}/payables/invoices?limit=50`, signal),
        fetchListCount(`${base}/inv-suite/boms`, signal),
        fetchListCount(`${base}/verp-suite/mfg/plans`, signal),
        fetchListCount(`${base}/verp-suite/qms/complaints`, signal),
        fetchListCount(`${base}/hrm-suite/leave-requests`, signal),
      ]);
      return { so, po, ar, ap, boms, plans, complaints, leaves };
    },
  });

  if (!canView) return <PermissionDeniedState />;

  const m = metricsQ.data ?? { so: 0, po: 0, ar: 0, ap: 0, boms: 0, plans: 0, complaints: 0, leaves: 0 };
  const barData = [
    { label: 'Bán hàng', value: m.so, color: CHART_COLORS[0], hint: 'đơn SO' },
    { label: 'Mua hàng', value: m.po, color: CHART_COLORS[1], hint: 'đơn PO' },
    { label: 'Phải thu', value: m.ar, color: CHART_COLORS[2], hint: 'hóa đơn AR' },
    { label: 'Phải trả', value: m.ap, color: CHART_COLORS[3], hint: 'hóa đơn AP' },
    { label: 'Kho & BOM', value: m.boms, color: CHART_COLORS[4], hint: 'BOM' },
    { label: 'Sản xuất', value: m.plans, color: CHART_COLORS[6], hint: 'kế hoạch' },
    { label: 'Chất lượng', value: m.complaints, color: CHART_COLORS[5], hint: 'khiếu nại' },
    { label: 'Nhân sự', value: m.leaves, color: CHART_COLORS[7], hint: 'đơn phép' },
  ];

  const donutData = [
    { label: 'Thương mại (SO + PO)', value: m.so + m.po, color: CHART_COLORS[0] },
    { label: 'Tài chính (AR + AP)', value: m.ar + m.ap, color: CHART_COLORS[2] },
    { label: 'Kho & Sản xuất', value: m.boms + m.plans, color: CHART_COLORS[4] },
    { label: 'Nhân sự & QMS', value: m.leaves + m.complaints, color: CHART_COLORS[3] },
  ];

  const visibleRoutes = routeRegistry.filter((r) => r.nav && !r.blockedBy && scope.can(r.permission));
  const domainCoverage = navDomains.map((d, idx) => ({
    label: DOMAIN_LABELS[d.id] ?? d.id,
    value: routesForDomain(d.id, visibleRoutes).length,
    color: CHART_COLORS[idx % CHART_COLORS.length]!,
    hint: 'chức năng',
  }));
  const navBase = `/t/${encodeURIComponent(scope.tenantId)}/c/${encodeURIComponent(scope.companyId)}`;

  return (
    <DocumentFrame title={t('s2.biaDashTitle')} status="active" subtitle={t('s2.biaDashDesc')}>
      <div className="space-y-6">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          {[
            { label: 'Tổng đơn thương mại (SO + PO)', value: m.so + m.po, color: CHART_COLORS[0], to: 'sales/orders' },
            { label: 'Tổng hóa đơn công nợ (AR + AP)', value: m.ar + m.ap, color: CHART_COLORS[2], to: 'finance/trial-balance' },
            { label: 'Định mức BOM & Kế hoạch SX', value: m.boms + m.plans, color: CHART_COLORS[4], to: 'inventory/boms' },
            { label: 'Hồ sơ Nhân sự & Chất lượng', value: m.leaves + m.complaints, color: CHART_COLORS[3], to: 'hrm/leaves' },
          ].map((card) => (
            <Link key={card.label} to={`${navBase}/${card.to}`} className="relative overflow-hidden rounded-surface border border-line bg-surface p-4 shadow-2xs transition-colors hover:border-accent">
              <span className="absolute inset-x-0 top-0 h-1" style={{ backgroundColor: card.color }} />
              <div className="text-xs font-medium text-fg-muted">{card.label}</div>
              <div className="mt-2 text-2xl font-bold text-fg tabular-nums">{card.value}</div>
            </Link>
          ))}
        </div>

        <div className="grid gap-4 lg:grid-cols-5">
          <div className="lg:col-span-3">
            <SectionCard title="Biểu đồ thống kê hoạt động 8 khối nghiệp vụ" subtitle="Số liệu thời gian thực theo công ty đang chọn">
              <VerticalBarChart data={barData} />
            </SectionCard>
          </div>
          <div className="lg:col-span-2">
            <SectionCard title="Tỷ trọng dữ liệu vận hành theo nhóm" subtitle="Phân bổ tổng thể giữa Thương mại, Tài chính, Kho/SX và Nhân sự">
              <DonutChart data={donutData} centerLabel="Bản ghi" />
            </SectionCard>
          </div>
        </div>

        <SectionCard title="Độ phủ phân hệ được cấp quyền trên hệ thống ERP" count={visibleRoutes.length} subtitle="Số lượng màn hình nghiệp vụ đang hoạt động theo 12 phân hệ">
          <div className="grid gap-6 md:grid-cols-2">
            <HorizontalProgressBars data={domainCoverage.slice(0, 6)} />
            <HorizontalProgressBars data={domainCoverage.slice(6)} />
          </div>
        </SectionCard>

        <SectionCard title="Cấu hình Dashboard theo vai trò (BI Registry)" count={q.data?.items.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
            : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => (
              <div key={x.id} className="flex flex-wrap items-center justify-between gap-2 p-4 text-sm">
                <span className="font-medium">{x.roleCode} — {x.title}</span>
                <span className="text-xs text-fg-muted">SLA {x.freshnessSlaSeconds}s · {formatDate(x.updatedAt, { locale: i18n.language, withTime: true })}</span>
              </div>
            ))}</div> : <EmptyState title={t('s2.empty')} />}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function WebCmsPagesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const tenant = tenantBasePath(scope.tenantId);
  const q = useQuery({ queryKey: scope.key('web', 'pages'), queryFn: ({ signal }) => listWebPages(tenant, signal), enabled: scope.can('web.page.view_draft') });
  if (!scope.can('web.page.view_draft')) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('s2.webPagesTitle')} status="active" subtitle={t('s2.webPagesDesc')}>
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => (
          <div key={x.id} className="flex flex-wrap items-center justify-between gap-2 p-4 text-sm">
            <div><span className="font-medium">{x.slug} ({x.locale}) — {x.title}</span> <span className="text-xs text-fg-muted">[{x.pageKind} v{x.revisionNo}]</span></div>
            <span className="text-xs text-fg-muted">{x.status} · {x.indexable ? 'index' : 'noindex'}</span>
          </div>
        ))}</div> : <EmptyState title={t('s2.empty')} />}
    </DocumentFrame>
  );
}

export function WebRedirectsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const tenant = tenantBasePath(scope.tenantId);
  const q = useQuery({ queryKey: scope.key('web', 'redirects'), queryFn: ({ signal }) => listWebRedirects(tenant, signal), enabled: scope.can('web.redirect.view') });
  if (!scope.can('web.redirect.view')) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('s2.webRedirectsTitle')} status="active" subtitle={t('s2.webRedirectsDesc')}>
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => (
          <div key={x.id} className="flex flex-wrap items-center justify-between gap-2 p-4 text-sm">
            <span className="font-mono">{x.sourcePath} → {x.targetPath ?? '410 Gone'}</span>
            <span className="text-xs text-fg-muted">{x.statusCode}</span>
          </div>
        ))}</div> : <EmptyState title={t('s2.empty')} />}
    </DocumentFrame>
  );
}

export function WebSeoGovernancePage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const tenant = tenantBasePath(scope.tenantId);
  const q = useQuery({ queryKey: scope.key('web', 'seo'), queryFn: ({ signal }) => getWebSeoGovernance(tenant, signal), enabled: scope.can('web.sitemap.view') });
  if (!scope.can('web.sitemap.view')) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('s2.webSeoTitle')} status="active" subtitle={t('s2.webSeoDesc')}>
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : q.data ? <div className="space-y-3 rounded-surface border border-line bg-surface p-4 text-sm">
          <p><strong>Private prefixes:</strong> {q.data.privateRoutePrefixes.join(', ')}</p>
          <p><strong>Allowed query params:</strong> {q.data.allowedQueryParams.join(', ')}</p>
          <p><strong>Consent required:</strong> {String(q.data.analyticsConsentRequired)}</p>
          <pre className="rounded-control bg-muted p-3 text-xs">{q.data.robotsTxt}</pre>
        </div> : <EmptyState title={t('s2.empty')} />}
    </DocumentFrame>
  );
}
