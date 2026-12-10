import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveAdvance, listAdvances, type EmployeeAdvanceDto } from './apApi';

export function EmployeeAdvancesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('ap', 'advances'), queryFn: ({ signal }) => listAdvances(base, signal), enabled: scope.can('ap.advance.view') });
  const appMut = useMutation({ mutationFn: (a: EmployeeAdvanceDto) => approveAdvance(base, a, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('ap', 'advances') }); } });
  if (!scope.can('ap.advance.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.advancesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.advancesDesc')}</p></div>
    {appMut.isError ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((a) => <article key={a.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{a.purpose} · {a.amount} {a.currencyCode} ({a.state})</h2><p className="text-xs text-fg-muted">due {a.dueDate} · settled {a.settledAmount}</p></div>
        {a.state === 'draft' && scope.can('ap.advance.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(a)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}
