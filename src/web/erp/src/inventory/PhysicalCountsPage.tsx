import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approvePhysicalCount, listPhysicalCounts, postPhysicalCount, type PhysicalCountDto } from './api';

export function PhysicalCountsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('inv', 'counts'), queryFn: ({ signal }) => listPhysicalCounts(base, signal), enabled: scope.can('inv.count.view') });
  const appMut = useMutation({ mutationFn: (x: PhysicalCountDto) => approvePhysicalCount(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('inv', 'counts') }); } });
  const postMut = useMutation({ mutationFn: (x: PhysicalCountDto) => postPhysicalCount(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('inv', 'counts') }); } });
  if (!scope.can('inv.count.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('inventory.countsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('inventory.countsDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {postMut.error ? <IamMutationError error={postMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.countDate} ({x.status})</h2><p className="text-xs text-fg-muted">Sys {x.systemQty} · Counted {x.countedQty ?? '—'} · Variance {x.varianceQty ?? '—'}</p></div>
        <div className="flex gap-2">
          {x.status === 'recorded' && scope.can('inv.count.approve_variance') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
          {x.status === 'approved' && scope.can('inv.count.post') ? <Button pending={postMut.isPending} onClick={() => postMut.mutate(x)}>{t('finance.postAction')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('inventory.empty')} />}
  </section>;
}
