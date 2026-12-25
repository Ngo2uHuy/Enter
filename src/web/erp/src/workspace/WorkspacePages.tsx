import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, PermissionDeniedState, ResponsiveTaskBar, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { routeRegistry } from '../routes/registry';
import { getWorkspacePref, saveWorkspacePref } from '../operations/api';
import { SectionCard, StatusBadge, translateStatus } from '../operations/uiHelpers';
import { CHART_COLORS, DonutChart, VerticalBarChart } from '../operations/DashboardCharts';

type Row = Record<string, unknown>;

async function fetchCountAndRows(url: string, signal: AbortSignal): Promise<Row[]> {
  try {
    const res = await apiFetch<{ items?: Row[] } | Row[]>(url, { signal });
    if (Array.isArray(res.data)) return res.data;
    return Array.isArray(res.data?.items) ? res.data.items : [];
  } catch {
    return [];
  }
}

export function WorkspacePage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();

  const canWorkspace = scope.can('uxd.workspace.view');
  const q = useQuery({
    queryKey: scope.key('uxd', 'pref'),
    queryFn: ({ signal }) => getWorkspacePref(base, signal),
    enabled: canWorkspace,
  });

  const soQ = useQuery({
    queryKey: scope.key('dash', 'so'),
    queryFn: ({ signal }) => fetchCountAndRows(`${base}/sales/orders?limit=20`, signal),
    enabled: canWorkspace && scope.can('sal.order.view'),
  });
  const poQ = useQuery({
    queryKey: scope.key('dash', 'po'),
    queryFn: ({ signal }) => fetchCountAndRows(`${base}/purchasing/orders?limit=20`, signal),
    enabled: canWorkspace && scope.can('pur.order.view'),
  });
  const apQ = useQuery({
    queryKey: scope.key('dash', 'ap'),
    queryFn: ({ signal }) => fetchCountAndRows(`${base}/payables/invoices?limit=20`, signal),
    enabled: canWorkspace && scope.can('ap.invoice.view'),
  });
  const arQ = useQuery({
    queryKey: scope.key('dash', 'ar'),
    queryFn: ({ signal }) => fetchCountAndRows(`${base}/receivables/invoices?limit=20`, signal),
    enabled: canWorkspace && scope.can('ar.invoice.view'),
  });
  const wfQ = useQuery({
    queryKey: scope.key('dash', 'wf'),
    queryFn: ({ signal }) => fetchCountAndRows(`${base}/workflow/tasks?limit=20`, signal),
    enabled: canWorkspace && scope.can('wfl.task.view'),
  });
  const leaveQ = useQuery({
    queryKey: scope.key('dash', 'leaves'),
    queryFn: ({ signal }) => fetchCountAndRows(`${base}/hrm-suite/leave-requests`, signal),
    enabled: canWorkspace && scope.can('hrm.leave_request.create'),
  });
  const bomQ = useQuery({
    queryKey: scope.key('dash', 'boms'),
    queryFn: ({ signal }) => fetchCountAndRows(`${base}/inv-suite/boms`, signal),
    enabled: canWorkspace && scope.can('inv.bom.manage'),
  });

  const saveMut = useMutation({
    mutationFn: (density: string) => saveWorkspacePref(base, density, q.data?.pinnedRoutesJson ?? '[]', q.data?.onboardingStepsJson ?? '[]', key.get()),
    retry: false,
    onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('uxd', 'pref') }); },
  });

  if (!canWorkspace) return <PermissionDeniedState />;

  const navBase = `/t/${encodeURIComponent(scope.tenantId)}/c/${encodeURIComponent(scope.companyId)}`;
  const allowedRoutes = routeRegistry.filter((r) => r.nav && !r.blockedBy && scope.can(r.permission));

  const kpis = [
    { label: t('dashboard.kpiSalesOrders'), value: soQ.data?.length ?? 0, to: 'sales/orders', show: scope.can('sal.order.view'), color: CHART_COLORS[0] },
    { label: t('dashboard.kpiPurchaseOrders'), value: poQ.data?.length ?? 0, to: 'purchasing/orders', show: scope.can('pur.order.view'), color: CHART_COLORS[1] },
    { label: t('dashboard.kpiArInvoices'), value: arQ.data?.length ?? 0, to: 'receivables/invoices', show: scope.can('ar.invoice.view'), color: CHART_COLORS[2] },
    { label: t('dashboard.kpiApInvoices'), value: apQ.data?.length ?? 0, to: 'payables/invoices', show: scope.can('ap.invoice.view'), color: CHART_COLORS[3] },
    { label: t('dashboard.kpiPendingApprovals'), value: wfQ.data?.length ?? 0, to: 'approvals/inbox', show: scope.can('wfl.task.view'), color: CHART_COLORS[5] },
    { label: t('dashboard.kpiActiveModules'), value: allowedRoutes.length, to: 'analytics/dashboards', show: true, color: CHART_COLORS[4] },
  ].filter((k) => k.show);

  const volumeChartData = [
    { label: 'Đơn bán SO', value: soQ.data?.length ?? 0, color: CHART_COLORS[0], hint: 'đơn' },
    { label: 'Đơn mua PO', value: poQ.data?.length ?? 0, color: CHART_COLORS[1], hint: 'đơn' },
    { label: 'Hóa đơn AR', value: arQ.data?.length ?? 0, color: CHART_COLORS[2], hint: 'hóa đơn' },
    { label: 'Hóa đơn AP', value: apQ.data?.length ?? 0, color: CHART_COLORS[3], hint: 'hóa đơn' },
    { label: 'Định mức BOM', value: bomQ.data?.length ?? 0, color: CHART_COLORS[4], hint: 'BOM' },
    { label: 'Nghỉ phép', value: leaveQ.data?.length ?? 0, color: CHART_COLORS[6], hint: 'đơn' },
    { label: 'Chờ duyệt', value: wfQ.data?.length ?? 0, color: CHART_COLORS[5], hint: 'yêu cầu' },
  ];

  const allDocs = [...(soQ.data ?? []), ...(poQ.data ?? []), ...(arQ.data ?? []), ...(apQ.data ?? []), ...(leaveQ.data ?? [])];
  let approvedCount = 0;
  let pendingCount = 0;
  let draftCount = 0;
  let otherCount = 0;
  for (const row of allDocs) {
    const st = String(row.status ?? row.state ?? '').toLowerCase();
    if (['approved', 'posted', 'confirmed', 'done', 'completed', 'active', 'closed'].includes(st)) approvedCount++;
    else if (['submitted', 'pending', 'pending_approval', 'open', 'in_progress'].includes(st)) pendingCount++;
    else if (st === 'draft') draftCount++;
    else otherCount++;
  }
  const statusDonutData = [
    { label: 'Đã duyệt / Ghi sổ', value: approvedCount, color: CHART_COLORS[4] },
    { label: 'Chờ duyệt / Đang xử lý', value: pendingCount, color: CHART_COLORS[3] },
    { label: 'Bản nháp', value: draftCount, color: CHART_COLORS[0] },
    { label: 'Hủy / Khác', value: otherCount, color: CHART_COLORS[5] },
  ];

  const quickActions = [
    { label: t('dashboard.qaNewSalesOrder'), to: 'sales/orders/new', perm: 'sal.order.create' },
    { label: t('dashboard.qaNewReceipt'), to: 'purchasing/receipts/new', perm: 'pur.receipt.post' },
    { label: t('dashboard.qaApprovalInbox'), to: 'approvals/inbox', perm: 'wfl.task.view' },
    { label: t('dashboard.qaTrialBalance'), to: 'finance/trial-balance', perm: 'fin.report.view' },
    { label: 'Dashboard BI & Thống kê', to: 'analytics/dashboards', perm: 'bia.dashboard.view' },
    { label: 'MCP Server & AI', to: 'integration/mcp-server', perm: 'int.mcp.view' },
    { label: t('dashboard.qaCrmLeads'), to: 'crm/leads', perm: 'crm.lead.view' },
    { label: t('dashboard.qaManufacturing'), to: 'mfg/production-orders', perm: 'mfg.production.manage' },
    { label: t('dashboard.qaPayroll'), to: 'payroll/runs', perm: 'pay.run.manage' },
    { label: t('verp.reservationsTitle'), to: 'inventory/material-reservations', perm: 'inv.reservation.manage' },
  ].filter((a) => scope.can(a.perm));

  const recentSo = (soQ.data ?? []).slice(0, 5);
  const recentAp = (apQ.data ?? []).slice(0, 5);

  return (
    <DocumentFrame
      title={t('dashboard.title')}
      status={translateStatus(q.data?.density ?? 'comfortable', i18n.language)}
      subtitle={t('dashboard.subtitle')}
      actions={
        <ResponsiveTaskBar>
          <Link
            to={`${navBase}/analytics/dashboards`}
            className="inline-flex h-9 items-center rounded-control border border-line bg-surface px-3 text-sm font-medium text-fg hover:bg-muted/50"
          >
            Xem Dashboard BI chi tiết
          </Link>
          <Button pending={saveMut.isPending} onClick={() => saveMut.mutate(q.data?.density === 'compact' ? 'comfortable' : 'compact')}>
            {t('ops.toggleDensity')}
          </Button>
        </ResponsiveTaskBar>
      }
    >
      <div className="space-y-6">
        {/* Live KPI Summary Cards */}
        <section aria-label={t('dashboard.kpiSection')} className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6">
          {kpis.map((k) => (
            <Link
              key={k.to}
              to={`${navBase}/${k.to}`}
              className="group relative overflow-hidden rounded-surface border border-line bg-surface p-4 shadow-2xs transition-all hover:border-accent"
            >
              <span className="absolute inset-x-0 top-0 h-1" style={{ backgroundColor: k.color }} />
              <div className="text-xs font-medium text-fg-muted">{k.label}</div>
              <div className="mt-2 text-2xl font-bold text-fg tabular-nums">
                {formatDecimal(String(k.value), { locale: i18n.language, maxFractionDigits: 0 })}
              </div>
            </Link>
          ))}
        </section>

        {/* Live Visual Analytics Charts */}
        <div className="grid gap-4 lg:grid-cols-5">
          <div className="lg:col-span-3">
            <SectionCard
              title="Biểu đồ lưu lượng chứng từ vận hành"
              subtitle="Tổng hợp trực tiếp theo thời gian thực từ các phân hệ lõi (RLS theo công ty hiện tại)"
            >
              <VerticalBarChart data={volumeChartData} />
            </SectionCard>
          </div>
          <div className="lg:col-span-2">
            <SectionCard
              title="Cơ cấu trạng thái chứng từ"
              subtitle="Tỷ trọng chứng từ đã duyệt, chờ xử lý và bản nháp"
            >
              <DonutChart data={statusDonutData} centerLabel="Chứng từ" />
            </SectionCard>
          </div>
        </div>

        {/* Quick Actions */}
        {quickActions.length > 0 && (
          <SectionCard title={t('dashboard.quickActions')}>
            <div className="flex flex-wrap gap-2">
              {quickActions.map((a) => (
                <Link
                  key={a.to}
                  to={`${navBase}/${a.to}`}
                  className="inline-flex min-h-9 items-center rounded-control border border-line bg-muted/60 px-3 py-1.5 text-sm font-medium text-fg transition-colors hover:border-accent hover:bg-accent/5"
                >
                  {a.label}
                </Link>
              ))}
            </div>
          </SectionCard>
        )}

        {/* Recent Operational Activity */}
        <div className="grid gap-4 lg:grid-cols-2">
          <SectionCard
            title={t('dashboard.recentSalesOrders')}
            count={recentSo.length}
            action={<Link to={`${navBase}/sales/orders`} className="text-xs font-medium text-accent hover:underline">{t('dashboard.viewAll')}</Link>}
          >
            {recentSo.length === 0 ? (
              <p className="text-sm text-fg-muted">{t('dashboard.noRecords')}</p>
            ) : (
              <ul className="divide-y divide-line text-sm">
                {recentSo.map((row, i) => (
                  <li key={String(row.id ?? i)} className="flex items-center justify-between gap-2 py-2.5">
                    <span className="font-mono text-xs">{String(row.orderNo ?? row.order_no ?? '—')}</span>
                    <span className="tabular-nums font-medium">{row.totalAmount ? formatDecimal(String(row.totalAmount), { locale: i18n.language }) : '—'}</span>
                    <StatusBadge status={String(row.status ?? '')} />
                  </li>
                ))}
              </ul>
            )}
          </SectionCard>

          <SectionCard
            title={t('dashboard.recentApInvoices')}
            count={recentAp.length}
            action={<Link to={`${navBase}/payables/invoices`} className="text-xs font-medium text-accent hover:underline">{t('dashboard.viewAll')}</Link>}
          >
            {recentAp.length === 0 ? (
              <p className="text-sm text-fg-muted">{t('dashboard.noRecords')}</p>
            ) : (
              <ul className="divide-y divide-line text-sm">
                {recentAp.map((row, i) => (
                  <li key={String(row.id ?? i)} className="flex items-center justify-between gap-2 py-2.5">
                    <span className="font-mono text-xs">{String(row.supplierInvoiceNo ?? row.invoiceNo ?? row.invoice_no ?? '—')}</span>
                    <span className="tabular-nums font-medium">{(row.totalAmount ?? row.grossAmount) ? formatDecimal(String(row.totalAmount ?? row.grossAmount), { locale: i18n.language }) : '—'}</span>
                    <StatusBadge status={String(row.state ?? row.status ?? '')} />
                  </li>
                ))}
              </ul>
            )}
          </SectionCard>
        </div>

        {/* Permitted Workspace Shortcuts */}
        <SectionCard title={t('dashboard.shortcuts')} count={allowedRoutes.length}>
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            {allowedRoutes.slice(0, 12).map((r) => (
              <Link key={r.path} to={`${navBase}/${r.path}`} className="rounded-surface border border-line bg-surface p-3 transition-colors hover:border-accent">
                <div className="text-xs font-mono text-fg-muted">{r.capability}</div>
                <div className="mt-1 text-sm font-medium text-fg">{t(`routes.${r.capability}:${r.path}`)}</div>
              </Link>
            ))}
          </div>
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function OnboardingPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  if (!scope.can('uxd.onboarding.view')) return <PermissionDeniedState />;
  const steps = [
    { id: 'company', perm: 'fnd.legal_entity.view', path: 'foundation/legal-entities', label: t('ops.stepCompany') },
    { id: 'coa', perm: 'mdm.coa.view', path: 'master-data/chart-of-accounts', label: t('ops.stepCoa') },
    { id: 'periods', perm: 'fin.period.view', path: 'finance/periods', label: t('ops.stepPeriods') },
    { id: 'cutover', perm: 'int.cutover.view', path: 'integration/cutover', label: t('ops.stepCutover') },
  ].filter((s) => scope.can(s.perm));
  const navBase = `/t/${encodeURIComponent(scope.tenantId)}/c/${encodeURIComponent(scope.companyId)}`;
  return (
    <DocumentFrame title={t('ops.onboardingTitle')} status="active" subtitle={t('ops.onboardingDesc')}>
      <ol className="divide-y divide-line rounded-surface border border-line bg-surface">
        {steps.map((s, idx) => (
          <li key={s.id} className="flex items-center justify-between gap-3 p-4">
            <span className="font-medium">{idx + 1}. {s.label}</span>
            <Link to={`${navBase}/${s.path}`} className="text-sm underline">{t('ops.openStep')}</Link>
          </li>
        ))}
      </ol>
    </DocumentFrame>
  );
}
