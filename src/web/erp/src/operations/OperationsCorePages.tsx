import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, Notice, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveOpsBackup, listOpsAlerts, listOpsBackups, type OpsBackupRestoreDto } from './api';
export { OpsQuotasAndJobsPage } from './OpsQuotasAndJobsPage';

export function OpsDeploysPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  if (!scope.can('ops.deploy.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('ops.deploysTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('ops.deploysDesc')}</p></div>
    <Notice tone="info" title={t('ops.deploysTitle')}>{t('ops.deploysPolicyNote')}</Notice>
  </section>;
}

export function OpsObservabilityPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = tenantBasePath(scope.tenantId);
  const q = useQuery({ queryKey: ['t', scope.tenantId, 'ops', 'alerts'], queryFn: ({ signal }) => listOpsAlerts(base, signal), enabled: scope.can('ops.observability.view') });
  if (!scope.can('ops.observability.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('ops.obsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('ops.obsDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.metricKey} ({x.status})</h2><p className="text-xs text-fg-muted">Threshold {x.thresholdText} · Owner {x.ownerTeam}</p>
      </article>)}</div> : <EmptyState title={t('ops.empty')} />}
  </section>;
}

export function OpsBackupsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: ['t', scope.tenantId, 'ops', 'backups'], queryFn: ({ signal }) => listOpsBackups(base, signal), enabled: scope.can('ops.backup.view') });
  const appMut = useMutation({ mutationFn: (x: OpsBackupRestoreDto) => approveOpsBackup(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: ['t', scope.tenantId, 'ops', 'backups'] }); } });
  if (!scope.can('ops.backup.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('ops.backupsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('ops.backupsDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.backupRef} ({x.status})</h2><p className="text-xs text-fg-muted">PITR {x.pitrTargetAt} · SHA256 {x.checksumSha256.slice(0, 12)}</p></div>
        {x.status === 'requested' && scope.can('ops.restore.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('ops.empty')} />}
  </section>;
}
