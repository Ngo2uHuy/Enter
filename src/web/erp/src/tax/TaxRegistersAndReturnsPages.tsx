import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { listVatFacts, listWithholdings } from './returnsApi';

export function TaxRegistersPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const [periodKey, setPeriodKey] = useState('');
  const q = useQuery({ queryKey: scope.key('tax', 'vat-facts', periodKey), queryFn: ({ signal }) => listVatFacts(base, signal, periodKey.trim() || undefined), enabled: scope.can('tax.register.view') });
  if (!scope.can('tax.register.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('tax.registersTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('tax.registersDesc')}</p></div>
    <input className="w-full max-w-sm rounded-control border border-line bg-surface px-3 py-2 text-sm" placeholder="2026-12" value={periodKey} onChange={(e) => setPeriodKey(e.target.value)} aria-label={t('tax.periodFilter')} />
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((f) => <article key={f.id} className="p-4">
        <h2 className="font-medium">{f.direction.toUpperCase()} · {f.taxCode} · {f.taxPeriodKey}</h2>
        <p className="text-xs text-fg-muted">{f.taxDate} · Net {f.netAmount} · Tax {f.taxAmount} {f.currencyCode} · {f.recoverable ? 'Recoverable' : 'Non-recoverable'} · {f.sourceType}</p>
      </article>)}</div> : <EmptyState title={t('tax.empty')} />}
  </section>;
}

export function TaxWithholdingPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('tax', 'withholdings'), queryFn: ({ signal }) => listWithholdings(base, signal), enabled: scope.can('tax.withholding.view') });
  if (!scope.can('tax.withholding.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('tax.withholdingTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('tax.withholdingDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((w) => <article key={w.id} className="p-4">
        <h2 className="font-medium">{w.kind} · {w.partyRef} ({w.status})</h2>
        <p className="text-xs text-fg-muted">{w.taxDate} · Gross {w.grossAmount} · Rate {w.taxRate} · Withheld {w.withheldAmount} {w.currencyCode} · {w.ruleVersion}</p>
      </article>)}</div> : <EmptyState title={t('tax.empty')} />}
  </section>;
}
