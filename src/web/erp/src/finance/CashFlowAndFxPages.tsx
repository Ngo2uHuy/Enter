import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, Notice, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { listLedgers } from './api';
import { listCashflowPolicies, listFxRevals, proposeCashflow } from './extendedApi';

export function FinanceReportsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  if (!scope.can('fin.report.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.reportsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.reportsDesc')}</p></div>
    <Notice tone="warning" title={t('page.blockedTitle')}>{t('finance.tbBlockedNote')}</Notice>
  </section>;
}

export function CashFlowPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [method, setMethod] = useState('indirect');
  const ledgers = useQuery({ queryKey: scope.key('fin', 'ledgers'), queryFn: ({ signal }) => listLedgers(base, signal), enabled: scope.can('fin.ledger.view') });
  const query = useQuery({ queryKey: scope.key('fin', 'cashflow'), queryFn: ({ signal }) => listCashflowPolicies(base, signal), enabled: scope.can('fin.cashflow.view') });
  const mut = useMutation({ mutationFn: () => proposeCashflow(base, { ledgerId: ledgers.data?.items[0]?.id, method }, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'cashflow') }); } });
  if (!scope.can('fin.cashflow.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-end justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.cashflowTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.cashflowDesc')}</p></div>
      {scope.can('fin.cashflow.configure') ? <div className="flex items-end gap-2">
        <select className="min-h-11 rounded-control border border-line bg-surface px-3" value={method} onChange={(e) => setMethod(e.target.value)}><option value="indirect">indirect</option><option value="direct">direct</option></select>
        <Button variant="primary" pending={mut.isPending} onClick={() => mut.mutate()}>{t('finance.proposeCashflow')}</Button>
      </div> : null}
    </div>
    {mut.isError ? <IamMutationError error={mut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((p) => <article key={p.id} className="p-4">
        <h2 className="font-medium">{p.method} · v{p.mappingVersion} ({p.status})</h2>
      </article>)}</div> : <EmptyState title={t('finance.noCashflow')} />}
  </section>;
}

export function FxRevaluationPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const query = useQuery({ queryKey: scope.key('fin', 'fx-reval'), queryFn: ({ signal }) => listFxRevals(base, signal), enabled: scope.can('fin.fx_reval.view') });
  if (!scope.can('fin.fx_reval.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.fxRevalTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.fxRevalDesc')}</p></div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((r) => <article key={r.id} className="p-4">
        <h2 className="font-medium">{r.currencyCode} · {r.revalDate} ({r.status})</h2>
        <p className="text-xs text-fg-muted">{r.postingMode} · buy {r.closingBuyRate} / sell {r.closingSellRate} · net {r.netGainLoss}</p>
      </article>)}</div> : <EmptyState title={t('finance.noFxReval')} />}
  </section>;
}
