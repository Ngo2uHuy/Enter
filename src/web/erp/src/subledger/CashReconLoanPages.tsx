import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { listBankLoans, listBankStatements, listPaymentBatches } from './cashApi';

export function BankStatementsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('cas', 'statements'), queryFn: ({ signal }) => listBankStatements(base, signal), enabled: scope.can('cas.statement.view') || scope.can('cas.recon.view') });
  if (!scope.can('cas.statement.view') && !scope.can('cas.recon.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.statementsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.statementsDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((s) => <article key={s.id} className="p-4">
        <h2 className="font-medium">{s.bankRef} · {s.amount} {s.currencyCode} ({s.reconciled ? 'reconciled' : 'unmatched'})</h2><p className="text-xs text-fg-muted">{s.statementDate} · {s.description}</p>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}

export function PaymentBatchesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('cas', 'batches'), queryFn: ({ signal }) => listPaymentBatches(base, signal), enabled: scope.can('cas.payment.export_bank_file') });
  if (!scope.can('cas.payment.export_bank_file')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.batchesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.batchesDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((b) => <article key={b.id} className="p-4">
        <h2 className="font-medium">{b.bankFormat} · {b.totalAmount} {b.currencyCode} ({b.status})</h2><p className="text-xs text-fg-muted">SHA256 {b.manifestSha256.slice(0, 12)} · exports {b.exportCount}</p>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}

export function BankLoansPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('cas', 'loans'), queryFn: ({ signal }) => listBankLoans(base, signal), enabled: scope.can('cas.loan.view') });
  if (!scope.can('cas.loan.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.loansTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.loansDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((l) => <article key={l.id} className="p-4">
        <h2 className="font-medium">{l.contractNo} — {l.lenderName} ({l.status})</h2><p className="text-xs text-fg-muted">Outstanding {l.outstandingPrincipal}/{l.principalAmount} {l.currencyCode} · rate {l.annualInterestRate} ({l.dayCountBasis}d) · {l.startDate} → {l.maturityDate}</p>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}
