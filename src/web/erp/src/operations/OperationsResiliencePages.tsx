import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveOpsFailover, listOpsFailover, listOpsSecurity, type OpsFailoverDrillDto } from './api';

export function OpsFailoverPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: ['t', scope.tenantId, 'ops', 'failover'], queryFn: ({ signal }) => listOpsFailover(base, signal), enabled: scope.can('ops.failover.request') });
  const appMut = useMutation({ mutationFn: (x: OpsFailoverDrillDto) => approveOpsFailover(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: ['t', scope.tenantId, 'ops', 'failover'] }); } });
  if (!scope.can('ops.failover.request')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('ops.failoverTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('ops.failoverDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.cellId} → {x.targetRegion} · {x.mode} ({x.status})</h2><p className="text-xs text-fg-muted">RPO ≤ {x.rpoTargetSec}s · RTO ≤ {x.rtoTargetSec}s · Fence {x.fencingToken}</p></div>
        {x.status === 'requested' && scope.can('ops.failover.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('ops.empty')} />}
  </section>;
}

export function OpsSecurityScansPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = tenantBasePath(scope.tenantId);
  const q = useQuery({ queryKey: ['t', scope.tenantId, 'ops', 'security'], queryFn: ({ signal }) => listOpsSecurity(base, signal), enabled: scope.can('ops.security_scan.view') });
  if (!scope.can('ops.security_scan.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('ops.securityTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('ops.securityDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.artifactKind} · {x.artifactRef} ({x.status})</h2><p className="text-xs text-fg-muted">Blockers {x.blockerCount}{x.exceptionReason ? ` · Exception: ${x.exceptionReason}` : ''}</p>
      </article>)}</div> : <EmptyState title={t('ops.empty')} />}
  </section>;
}
