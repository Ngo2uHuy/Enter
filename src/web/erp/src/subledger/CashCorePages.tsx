import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveCashPayment, listCashAccounts, listCashPayments, listCashTransfers, releaseCashPayment, type CashPaymentDto } from './cashApi';

export function CashAccountsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('cas', 'accounts'), queryFn: ({ signal }) => listCashAccounts(base, signal), enabled: scope.can('cas.account.view') });
  if (!scope.can('cas.account.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.cashAccountsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.cashAccountsDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((a) => <article key={a.id} className="p-4">
        <h2 className="font-medium">{a.code} — {a.name} ({a.status})</h2><p className="text-xs text-fg-muted">{a.accountKind} · {a.bankName ?? 'Cash'} · {a.accountNumber ?? '—'} · {a.currencyCode}</p>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}

export function CashPaymentsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('cas', 'payments'), queryFn: ({ signal }) => listCashPayments(base, signal), enabled: scope.can('cas.payment.view') });
  const done = () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('cas', 'payments') }); };
  const appMut = useMutation({ mutationFn: (p: CashPaymentDto) => approveCashPayment(base, p, key.get()), retry: false, onSuccess: done });
  const relMut = useMutation({ mutationFn: (p: CashPaymentDto) => releaseCashPayment(base, p, key.get()), retry: false, onSuccess: done });
  if (!scope.can('cas.payment.view')) return <PermissionDeniedState />;
  const err = appMut.error ?? relMut.error;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.cashPaymentsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.cashPaymentsDesc')}</p></div>
    {err ? <IamMutationError error={err} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((p) => <article key={p.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{p.direction} · {p.amount} {p.currencyCode} ({p.state})</h2><p className="text-xs text-fg-muted">{p.paymentDate} · {p.beneficiarySnapshot} · {p.purpose}</p></div>
        <div className="flex gap-2">
          {p.state === 'draft' && scope.can('cas.payment.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(p)}>{t('finance.approveAction')}</Button> : null}
          {p.state === 'approved' && scope.can('cas.payment.release') ? <Button pending={relMut.isPending} onClick={() => relMut.mutate(p)}>{t('subledger.releaseAction')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}

export function CashTransfersPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('cas', 'transfers'), queryFn: ({ signal }) => listCashTransfers(base, signal), enabled: scope.can('cas.transfer.view') });
  if (!scope.can('cas.transfer.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.cashTransfersTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.cashTransfersDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.transferDate} · {x.amount} {x.currencyCode} ({x.state})</h2><p className="text-xs text-fg-muted">Fee {x.feeAmount}</p>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}
