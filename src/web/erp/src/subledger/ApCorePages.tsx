import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { listApInvoices, listApNotes, listApPrepayments, postApInvoice, toggleApHold, type ApInvoiceDto } from './apApi';

export function ApInvoicesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('ap', 'invoices'), queryFn: ({ signal }) => listApInvoices(base, signal), enabled: scope.can('ap.invoice.view') });
  const done = () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('ap', 'invoices') }); };
  const postMut = useMutation({ mutationFn: (x: ApInvoiceDto) => postApInvoice(base, x, key.get()), retry: false, onSuccess: done });
  const holdMut = useMutation({ mutationFn: (x: { inv: ApInvoiceDto; hold: boolean }) => toggleApHold(base, x.inv, x.hold, x.hold ? 'Dispute hold' : 'Verified exception', key.get()), retry: false, onSuccess: done });
  if (!scope.can('ap.invoice.view')) return <PermissionDeniedState />;
  const err = postMut.error ?? holdMut.error;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.apInvoicesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.apInvoicesDesc')}</p></div>
    {err ? <IamMutationError error={err} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.supplierInvoiceNo} ({x.state}{x.isHeld ? ' · HELD' : ''})</h2><p className="text-xs text-fg-muted">{x.invoiceDate} · due {x.dueDate} · total {x.totalAmount} · open {x.openAmount} {x.currencyCode}</p></div>
        <div className="flex gap-2">
          {!x.isHeld && x.state !== 'posted' && scope.can('ap.invoice.post') ? <Button pending={postMut.isPending} onClick={() => postMut.mutate(x)}>{t('subledger.postAction')}</Button> : null}
          {x.isHeld && scope.can('ap.hold.release') ? <Button pending={holdMut.isPending} onClick={() => holdMut.mutate({ inv: x, hold: false })}>{t('subledger.releaseHold')}</Button> : null}
          {!x.isHeld && scope.can('ap.hold.apply') ? <Button pending={holdMut.isPending} onClick={() => holdMut.mutate({ inv: x, hold: true })}>{t('subledger.applyHold')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}

export function ApPrepaymentsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('ap', 'prepayments'), queryFn: ({ signal }) => listApPrepayments(base, signal), enabled: scope.can('ap.prepayment.view') });
  if (!scope.can('ap.prepayment.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.apPrepaymentsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.apPrepaymentsDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.prepaymentDate} · {x.amount} {x.currencyCode} ({x.state})</h2><p className="text-xs text-fg-muted">Remaining {x.remainingAmount}</p>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}

export function ApNotesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('ap', 'notes'), queryFn: ({ signal }) => listApNotes(base, signal), enabled: scope.can('ap.note.view') });
  if (!scope.can('ap.note.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.apNotesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.apNotesDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.noteKind} · {x.amount} ({x.state})</h2><p className="text-xs text-fg-muted">{x.noteDate} · {x.reason}</p>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}
