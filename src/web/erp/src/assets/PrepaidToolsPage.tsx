import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { allocatePrepaidPeriod, listPrepaidTools, transitionCcdc, type PrepaidToolItemDto } from './api';

export function PrepaidToolsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('ast', 'prepaid'), queryFn: ({ signal }) => listPrepaidTools(base, signal), enabled: scope.can('ast.prepaid.view') });
  const done = () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('ast', 'prepaid') }); };
  const allocMut = useMutation({ mutationFn: (p: PrepaidToolItemDto) => allocatePrepaidPeriod(base, p, key.get()), retry: false, onSuccess: done });
  const retMut = useMutation({ mutationFn: (p: PrepaidToolItemDto) => transitionCcdc(base, p, 'returned', key.get()), retry: false, onSuccess: done });
  const woMut = useMutation({ mutationFn: (p: PrepaidToolItemDto) => transitionCcdc(base, p, 'written_off', key.get()), retry: false, onSuccess: done });
  if (!scope.can('ast.prepaid.view')) return <PermissionDeniedState />;
  const err = allocMut.error ?? retMut.error ?? woMut.error;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('assets.prepaidTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('assets.prepaidDesc')}</p></div>
    {err ? <IamMutationError error={err} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((p) => <article key={p.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{p.code} — {p.name} ({p.status})</h2><p className="text-xs text-fg-muted">{p.itemKind} · {p.allocatedAmount}/{p.totalAmount} {p.currencyCode} · {p.allocatedPeriods}/{p.totalPeriods} · {p.locationName ?? '—'}</p></div>
        <div className="flex flex-wrap gap-2">
          {p.status === 'active' && scope.can('ast.prepaid.post') ? <Button pending={allocMut.isPending} onClick={() => allocMut.mutate(p)}>{t('assets.allocateAction')}</Button> : null}
          {p.status === 'active' && scope.can('ast.ccdc.return') ? <Button variant="secondary" pending={retMut.isPending} onClick={() => retMut.mutate(p)}>{t('assets.returnCcdcAction')}</Button> : null}
          {p.status === 'active' && scope.can('ast.ccdc.write_off') ? <Button variant="secondary" pending={woMut.isPending} onClick={() => woMut.mutate(p)}>{t('assets.writeOffCcdcAction')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('assets.empty')} />}
  </section>;
}
