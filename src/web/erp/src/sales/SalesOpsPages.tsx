import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { listCreditChecks, listSalesDeliveries, overrideCreditHold, type CreditCheckDto } from './api';
export { InvoiceRequestsPage, SalesReturnsPage } from './SalesReturnsPages';

export function CreditChecksPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const q = useQuery({ queryKey: scope.key('sal', 'credit'), queryFn: ({ signal }) => listCreditChecks(base, signal), enabled: scope.can('sal.credit_check.view') });
  const ovMut = useMutation({ mutationFn: (x: CreditCheckDto) => overrideCreditHold(base, x, reason || 'Approved limit override', key.get()), retry: false, onSuccess: () => { key.rotate(); setReason(''); void client.invalidateQueries({ queryKey: scope.key('sal', 'credit') }); } });
  if (!scope.can('sal.credit_check.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('sales.creditTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('sales.creditDesc')}</p></div>
    <Input aria-label={t('sales.overrideReason')} placeholder={t('sales.overrideReason')} value={reason} onChange={(e) => setReason(e.target.value)} />
    {ovMut.error ? <IamMutationError error={ovMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.status} · Overdue: {String(x.hasOverdue)}</h2><p className="text-xs text-fg-muted">Limit {x.creditLimit} · Exposure {x.currentExposure} · Order {x.orderAmount}</p></div>
        {x.status === 'held' && scope.can('sal.credit_hold.override') ? <Button pending={ovMut.isPending} onClick={() => ovMut.mutate(x)}>{t('sales.overrideAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('sales.empty')} />}
  </section>;
}

export function SalesDeliveriesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const canView = scope.can('sal.reservation.view') || scope.can('sal.delivery.view');
  const q = useQuery({ queryKey: scope.key('sal', 'deliveries'), queryFn: ({ signal }) => listSalesDeliveries(base, signal), enabled: canView });
  if (!canView) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('sales.deliveriesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('sales.deliveriesDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.deliveryNo} ({x.status})</h2><p className="text-xs text-fg-muted">{x.deliveryDate} · Qty {x.quantity} (Ret {x.returnedQty}) · ControlTransferred: {String(x.controlTransferred)}</p>
      </article>)}</div> : <EmptyState title={t('sales.empty')} />}
  </section>;
}
