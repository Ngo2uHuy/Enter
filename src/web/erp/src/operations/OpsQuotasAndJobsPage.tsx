import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { getOpsQuota, listOpsJobs } from './api';

export function OpsQuotasAndJobsPage({ mode }: { mode: 'quotas' | 'jobs' }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = tenantBasePath(scope.tenantId);
  const qq = useQuery({ queryKey: ['t', scope.tenantId, 'ops', 'quota'], queryFn: ({ signal }) => getOpsQuota(base, signal), enabled: mode === 'quotas' && scope.can('ops.quota.view') });
  const jq = useQuery({ queryKey: ['t', scope.tenantId, 'ops', 'jobs'], queryFn: ({ signal }) => listOpsJobs(base, signal), enabled: mode === 'jobs' && scope.can('ops.job.view') });
  if (mode === 'quotas' && !scope.can('ops.quota.view')) return <PermissionDeniedState />;
  if (mode === 'jobs' && !scope.can('ops.job.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t(mode === 'quotas' ? 'ops.quotasTitle' : 'ops.jobsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t(mode === 'quotas' ? 'ops.quotasDesc' : 'ops.jobsDesc')}</p></div>
    {mode === 'quotas'
      ? (qq.isPending ? <LoadingState /> : qq.isError ? <ErrorState problem={isApiError(qq.error) ? qq.error.toProblem() : null} onRetry={() => void qq.refetch()} />
        : qq.data ? <div className="rounded-surface border border-line bg-surface p-4 text-sm">RPM {qq.data.rpmLimit} · Burst {qq.data.burstLimit} · Concurrency {qq.data.concurrencyLimit}</div> : <EmptyState title={t('ops.empty')} />)
      : (jq.isPending ? <LoadingState /> : jq.isError ? <ErrorState problem={isApiError(jq.error) ? jq.error.toProblem() : null} onRetry={() => void jq.refetch()} />
        : jq.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{jq.data.items.map((x) => <article key={x.id} className="p-4">
          <h2 className="font-medium">{x.jobType} ({x.status})</h2><p className="text-xs text-fg-muted">Attempts {x.attempts} · RunAt {x.runAt}</p>
        </article>)}</div> : <EmptyState title={t('ops.empty')} />)}
  </section>;
}
