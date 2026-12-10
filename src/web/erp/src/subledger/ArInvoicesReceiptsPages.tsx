import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { listArInvoices, listArReceipts, postArInvoice, type ArInvoiceDto } from './arApi';

export function ArInvoicesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('ar', 'invoices'), queryFn: ({ signal }) => listArInvoices(base, signal), enabled: scope.can('ar.invoice.view') });
  const postMut = useMutation({ mutationFn: (x: ArInvoiceDto) => postArInvoice(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('ar', 'invoices') }); } });
  if (!scope.can('ar.invoice.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.arInvoicesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.arInvoicesDesc')}</p></div>
    {postMut.isError ? <IamMutationError error={postMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.invoiceNumber ?? x.id.slice(0, 8)} ({x.state})</h2><p className="text-xs text-fg-muted">{x.invoiceDate} · due {x.dueDate} · total {x.totalAmount} · open {x.openAmount} {x.currencyCode}</p></div>
        {x.state !== 'posted' && scope.can('ar.invoice.post') ? <Button pending={postMut.isPending} onClick={() => postMut.mutate(x)}>{t('subledger.postAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}

export function ArReceiptsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('ar', 'receipts'), queryFn: ({ signal }) => listArReceipts(base, signal), enabled: scope.can('ar.receipt.view') });
  if (!scope.can('ar.receipt.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.arReceiptsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.arReceiptsDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.receiptDate} · {x.amount} {x.currencyCode} ({x.state})</h2><p className="text-xs text-fg-muted">Unapplied {x.unappliedAmount}</p>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}
