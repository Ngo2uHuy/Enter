import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveSalesReturn, listInvoiceRequests, listSalesReturns, type SalesReturnDto } from './api';

export function InvoiceRequestsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('sal', 'ireqs'), queryFn: ({ signal }) => listInvoiceRequests(base, signal), enabled: scope.can('sal.invoice_request.view') });
  if (!scope.can('sal.invoice_request.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('sales.invoiceReqsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('sales.invoiceReqsDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.requestRef} ({x.status})</h2><p className="text-xs text-fg-muted">BillableQty {x.billableQty} · Amount {x.billableAmount} {x.currencyCode}</p>
      </article>)}</div> : <EmptyState title={t('sales.empty')} />}
  </section>;
}

export function SalesReturnsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('sal', 'returns'), queryFn: ({ signal }) => listSalesReturns(base, signal), enabled: scope.can('sal.return.view') });
  const appMut = useMutation({ mutationFn: (x: SalesReturnDto) => approveSalesReturn(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('sal', 'returns') }); } });
  if (!scope.can('sal.return.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('sales.returnsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('sales.returnsDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.returnNo} ({x.status})</h2><p className="text-xs text-fg-muted">Qty {x.quantity} · {x.reason}</p></div>
        {x.status === 'draft' && scope.can('sal.return.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('sales.empty')} />}
  </section>;
}
