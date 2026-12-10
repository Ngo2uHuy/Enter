import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveSalesOrder, approveSalesQuote, listSalesOrders, listSalesQuotes, type SalesOrderDto, type SalesQuoteDto } from './api';
export { PriceListsPage } from './PriceListsPage';

export function SalesQuotesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('sal', 'quotes'), queryFn: ({ signal }) => listSalesQuotes(base, signal), enabled: scope.can('sal.quote.view') });
  const appMut = useMutation({ mutationFn: (x: SalesQuoteDto) => approveSalesQuote(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('sal', 'quotes') }); } });
  if (!scope.can('sal.quote.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('sales.quotesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('sales.quotesDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.quoteNo} rev.{x.revisionNo} ({x.status})</h2><p className="text-xs text-fg-muted">Qty {x.quantity} · Total {x.totalAmount} {x.currencyCode} · Valid until {x.validUntil}</p></div>
        {x.status === 'submitted' && scope.can('sal.quote.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('sales.empty')} />}
  </section>;
}

export function SalesOrdersPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('sal', 'orders'), queryFn: ({ signal }) => listSalesOrders(base, signal), enabled: scope.can('sal.order.view') });
  const appMut = useMutation({ mutationFn: (x: SalesOrderDto) => approveSalesOrder(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('sal', 'orders') }); } });
  if (!scope.can('sal.order.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('sales.ordersTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('sales.ordersDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.orderNo} rev.{x.revisionNo} ({x.status})</h2><p className="text-xs text-fg-muted">{x.orderDate} · Ord {x.quantity} · Deliv {x.deliveredQty} · Backorder {x.remainingQty} · Total {x.totalAmount} {x.currencyCode}</p></div>
        <Link className="text-accent underline" to={`new?orderId=${x.id}`}>{t('ux.soOpen')}</Link>
        {x.status === 'submitted' && scope.can('sal.order.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('sales.empty')} />}
  </section>;
}
