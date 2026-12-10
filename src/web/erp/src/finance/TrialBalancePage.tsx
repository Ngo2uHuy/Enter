import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { DocumentFrame, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { getTrialBalance, listLedgers, listPeriods } from './api';

/** UX-05 (/finance/trial-balance): bảng cân đối số phát sinh có cutoff as-of, đối chiếu Dr=Cr và drill-down sang sổ bút toán theo ACL. */
export function TrialBalancePage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const ledgers = useQuery({ queryKey: scope.key('fin', 'ledgers'), queryFn: ({ signal }) => listLedgers(base, signal), enabled: scope.can('fin.report.view') });
  const periods = useQuery({ queryKey: scope.key('fin', 'periods'), queryFn: ({ signal }) => listPeriods(base, signal), enabled: scope.can('fin.period.view') });
  const [ledgerId, setLedgerId] = useState('');
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const activeLedger = ledgerId || ledgers.data?.items[0]?.id || '';
  const tb = useQuery({
    queryKey: scope.key('fin', 'tb', activeLedger, fromDate, toDate),
    queryFn: ({ signal }) => getTrialBalance(base, activeLedger, fromDate, toDate, signal),
    enabled: scope.can('fin.report.view') && Boolean(activeLedger) && Boolean(fromDate && toDate) && toDate >= fromDate,
  });

  if (!scope.can('fin.report.view')) return <PermissionDeniedState />;
  const navBase = `/t/${encodeURIComponent(scope.tenantId)}/c/${encodeURIComponent(scope.companyId)}`;
  const balanced = tb.data ? tb.data.totals.closingDebit === tb.data.totals.closingCredit && tb.data.totals.periodDebit === tb.data.totals.periodCredit : true;

  return (
    <DocumentFrame title={t('ux.tbTitle')} status={balanced ? 'posted' : 'failed'} subtitle={t('ux.tbDesc')}>
      <div className="grid gap-4 rounded-surface border border-line bg-surface p-4 sm:grid-cols-3">
        <Field label={t('ux.ledgerId')}><select className="rounded-control border border-line bg-surface p-2" value={activeLedger} onChange={(e) => setLedgerId(e.target.value)}><option value="">{t('ux.chooseLedger')}</option>{ledgers.data?.items.map((l) => <option key={l.id} value={l.id}>{l.code} — {l.name}</option>)}</select></Field>
        {scope.can('fin.period.view') ? <Field label={t('ux.period')}><select className="rounded-control border border-line bg-surface p-2" value="" onChange={(e) => { const p = periods.data?.items.find((p) => p.id === e.target.value); if (p) { setFromDate(p.startDate); setToDate(p.endDate); } }}><option value="">{t('ux.choosePeriod')}</option>{periods.data?.items.filter((p) => p.ledgerId === activeLedger).map((p) => <option key={p.id} value={p.id}>{p.fiscalYear}/{p.periodNo} · {p.startDate} → {p.endDate}</option>)}</select></Field> : null}
        <Field label={t('ux.fromDate')}><Input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} /></Field>
        <Field label={t('ux.toDate')}><Input type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} /></Field>
      </div>
      {ledgers.isError ? <ErrorState problem={isApiError(ledgers.error) ? ledgers.error.toProblem() : null} onRetry={() => void ledgers.refetch()} /> : null}
      {periods.isError ? <ErrorState problem={isApiError(periods.error) ? periods.error.toProblem() : null} onRetry={() => void periods.refetch()} /> : null}
      {!fromDate || !toDate || toDate < fromDate ? <p>{t('ux.chooseReportRange')}</p> : tb.isPending ? <LoadingState /> : tb.isError ? <ErrorState problem={isApiError(tb.error) ? tb.error.toProblem() : null} onRetry={() => void tb.refetch()} />
        : tb.data && tb.data.rows.length ? (
          <div className="overflow-x-auto rounded-surface border border-line bg-surface">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-line bg-muted text-xs">
                <tr><th className="p-3">Account</th><th className="p-3">Open Dr/Cr</th><th className="p-3">Period Dr/Cr</th><th className="p-3">Close Dr/Cr</th><th className="p-3">Drill-down</th></tr>
              </thead>
              <tbody className="divide-y divide-line">
                {tb.data.rows.map((r) => (
                  <tr key={r.accountId}>
                    <td className="p-3 font-medium">{r.accountCode} — {r.accountName}</td>
                    <td className="p-3 font-mono text-xs">{r.openingDebit} / {r.openingCredit}</td>
                    <td className="p-3 font-mono text-xs">{r.periodDebit} / {r.periodCredit}</td>
                    <td className="p-3 font-mono text-xs">{r.closingDebit} / {r.closingCredit}</td>
                    <td className="p-3">{scope.can('fin.journal.view') && scope.can('fin.report.drilldown') ? <Link className="underline" to={`${navBase}/finance/journals?${new URLSearchParams({ ledgerId: activeLedger, accountId: r.accountId, fromDate, toDate, state: 'posted' })}`}>{t('ux.drilldown')}</Link> : '—'}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot className="border-t border-line bg-muted font-mono text-xs font-semibold">
                <tr>
                  <td className="p-3">Totals ({tb.data.currency} · AsOf {tb.data.asOf})</td>
                  <td className="p-3">{tb.data.totals.openingDebit} / {tb.data.totals.openingCredit}</td>
                  <td className="p-3">{tb.data.totals.periodDebit} / {tb.data.totals.periodCredit}</td>
                  <td className="p-3">{tb.data.totals.closingDebit} / {tb.data.totals.closingCredit}</td>
                  <td className="p-3">{balanced ? 'Dr = Cr' : 'UNBALANCED'}</td>
                </tr>
              </tfoot>
            </table>
          </div>
        ) : <EmptyState title={t('ux.tbEmpty')} />}
    </DocumentFrame>
  );
}
