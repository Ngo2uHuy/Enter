import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveProvision, listProvisions, listTranslations, type ProvisionDto } from './extendedApi';

export function TranslationPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const query = useQuery({ queryKey: scope.key('fin', 'translations'), queryFn: ({ signal }) => listTranslations(base, signal), enabled: scope.can('fin.translation.view') });
  if (!scope.can('fin.translation.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.translationTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.translationDesc')}</p></div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((r) => <article key={r.id} className="p-4">
        <h2 className="font-medium">{r.sourceCurrency} → {r.targetCurrency} ({r.status})</h2>
        <p className="text-xs text-fg-muted">close {r.closingRate} · avg {r.averageRate} · hist {r.historicalRate} · equity diff {r.translationEquityDiff}</p>
      </article>)}</div> : <EmptyState title={t('finance.noTranslations')} />}
  </section>;
}

export function ProvisionsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const query = useQuery({ queryKey: scope.key('fin', 'provisions'), queryFn: ({ signal }) => listProvisions(base, signal), enabled: scope.can('fin.provision.view') });
  const appMut = useMutation({ mutationFn: (p: ProvisionDto) => approveProvision(base, p, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'provisions') }); } });
  if (!scope.can('fin.provision.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.provisionsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.provisionsDesc')}</p></div>
    {appMut.isError ? <IamMutationError error={appMut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((p) => <article key={p.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{p.provisionKind} · {p.amount} {p.currencyCode} ({p.status})</h2><p className="text-xs text-fg-muted">{p.basisSummary}</p></div>
        {p.status === 'calculated' && scope.can('fin.provision.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(p)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('finance.noProvisions')} />}
  </section>;
}
