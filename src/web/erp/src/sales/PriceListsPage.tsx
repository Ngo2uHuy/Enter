import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approvePriceList, listPriceLists, type PriceListDto } from './api';

export function PriceListsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('sal', 'price-lists'), queryFn: ({ signal }) => listPriceLists(base, signal), enabled: scope.can('sal.price_list.view') });
  const appMut = useMutation({ mutationFn: (x: PriceListDto) => approvePriceList(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('sal', 'price-lists') }); } });
  if (!scope.can('sal.price_list.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('sales.priceListsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('sales.priceListsDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.code} — {x.name} ({x.status})</h2><p className="text-xs text-fg-muted">Price {x.unitPrice} {x.currencyCode} · MaxDisc {x.maxDiscountPct} · {x.effectiveFrom}</p></div>
        {x.status === 'draft' && scope.can('sal.price_list.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('sales.empty')} />}
  </section>;
}
