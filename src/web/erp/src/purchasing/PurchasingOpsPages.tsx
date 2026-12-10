import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveMatchException, approvePurchaseReturn, listInvoiceMatches, listPurchaseReturns, type InvoiceMatchDto, type PurchaseReturnDto } from './api';

export function InvoiceMatchingPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const q = useQuery({ queryKey: scope.key('pur', 'matches'), queryFn: ({ signal }) => listInvoiceMatches(base, signal), enabled: scope.can('pur.invoice.view') });
  const ovMut = useMutation({ mutationFn: (x: InvoiceMatchDto) => approveMatchException(base, x, reason || 'Approved variance', key.get()), retry: false, onSuccess: () => { key.rotate(); setReason(''); void client.invalidateQueries({ queryKey: scope.key('pur', 'matches') }); } });
  if (!scope.can('pur.invoice.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('purchasing.matchesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('purchasing.matchesDesc')}</p></div>
    <Input aria-label={t('purchasing.exceptionReason')} placeholder={t('purchasing.exceptionReason')} value={reason} onChange={(e) => setReason(e.target.value)} />
    {ovMut.error ? <IamMutationError error={ovMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.matchMode} · {x.status}</h2><p className="text-xs text-fg-muted">InvQty {x.invoiceQty} (Rec {x.receiptQty}, Var {x.qtyVariance}) · InvAmt {x.invoiceAmount} (PriceVar {x.priceVariance})</p></div>
        {x.status === 'held' && scope.can('pur.invoice.approve_exception') ? <Button pending={ovMut.isPending} onClick={() => ovMut.mutate(x)}>{t('purchasing.overrideAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('purchasing.empty')} />}
  </section>;
}

export function PurchaseReturnsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('pur', 'returns'), queryFn: ({ signal }) => listPurchaseReturns(base, signal), enabled: scope.can('pur.return.view') });
  const appMut = useMutation({ mutationFn: (x: PurchaseReturnDto) => approvePurchaseReturn(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('pur', 'returns') }); } });
  if (!scope.can('pur.return.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('purchasing.returnsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('purchasing.returnsDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.returnNo} ({x.status})</h2><p className="text-xs text-fg-muted">Qty {x.quantity} · {x.reason}</p></div>
        {x.status === 'draft' && scope.can('pur.return.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('purchasing.empty')} />}
  </section>;
}
