import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveDsr, listBreaches, listConsents, listDpas, listDsrs, type PrivacyDsrDto } from './api';

export function PrivacyPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const key = useIdempotencyKey();
  const canView = scope.can('grc.privacy.consent.view') || scope.can('grc.privacy.dsr.view');
  const cq = useQuery({ queryKey: ['t', scope.tenantId, 'priv', 'consents'], queryFn: ({ signal }) => listConsents(base, signal), enabled: scope.can('grc.privacy.consent.view') });
  const dq = useQuery({ queryKey: ['t', scope.tenantId, 'priv', 'dsrs'], queryFn: ({ signal }) => listDsrs(base, signal), enabled: scope.can('grc.privacy.dsr.view') });
  const bq = useQuery({ queryKey: ['t', scope.tenantId, 'priv', 'breaches'], queryFn: ({ signal }) => listBreaches(base, signal), enabled: scope.can('grc.privacy.consent.view') });
  const pq = useQuery({ queryKey: ['t', scope.tenantId, 'priv', 'dpas'], queryFn: ({ signal }) => listDpas(base, signal), enabled: scope.can('grc.privacy.dpa.view') });
  const appMut = useMutation({ mutationFn: (x: PrivacyDsrDto) => approveDsr(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: ['t', scope.tenantId, 'priv', 'dsrs'] }); } });
  if (!canView) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('ops.privacyTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('ops.privacyDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    <p className="text-xs text-fg-muted">Consents: {cq.data?.items.length ?? 0} · DSRs: {dq.data?.items.length ?? 0} · Breaches: {bq.data?.items.length ?? 0} · DPAs: {pq.data?.items.length ?? 0}</p>
    {dq.isPending ? <LoadingState /> : dq.isError ? <ErrorState problem={isApiError(dq.error) ? dq.error.toProblem() : null} onRetry={() => void dq.refetch()} />
      : dq.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{dq.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.requestNo} · {x.requestKind} ({x.status})</h2><p className="text-xs text-fg-muted">{x.subjectRef} · SLA {x.slaDueAt} · Statutory finance preserved: {String(x.preservesStatutoryFinance)}</p></div>
        {x.status === 'open' && scope.can('grc.privacy.dsr.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('ops.empty')} />}
  </section>;
}
