import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState, ResponsiveTaskBar, formatDate, formatDecimal } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { getTrialBalance, listLedgers, listPeriods, type TrialBalanceDto } from './api';

function csvCell(value: string): string {
  const safe = /^[=+\-@\t\r]/.test(value) ? `'${value}` : value;
  return `"${safe.replace(/"/g, '""')}"`;
}

function downloadTrialBalanceCsv(data: TrialBalanceDto) {
  const header = ['account_code', 'account_name', 'opening_debit', 'opening_credit', 'period_debit', 'period_credit', 'closing_debit', 'closing_credit', 'currency', 'as_of'];
  const lines = [
    header.join(','),
    ...data.rows.map((r) => [
      csvCell(r.accountCode), csvCell(r.accountName),
      r.openingDebit, r.openingCredit, r.periodDebit, r.periodCredit, r.closingDebit, r.closingCredit,
      data.currency, data.asOf,
    ].join(',')),
  ];
  const blob = new Blob([lines.join('\r\n')], { type: 'text/csv;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = `trial-balance-${data.fromDate}-${data.toDate}.csv`;
  a.click();
  URL.revokeObjectURL(url);
}

/** UX-05 (/finance/trial-balance): bảng cân đối số phát sinh có cutoff as-of, đối chiếu Dr=Cr, xuất CSV theo quyền và drill-down sang sổ bút toán theo ACL. */
export function TrialBalancePage() {
  const { t, i18n } = useTranslation();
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
  const fmt = (v: string) => formatDecimal(v, { locale: i18n.language });

  return (
    <DocumentFrame title={t('ux.tbTitle')} status={balanced ? 'posted' : 'failed'} subtitle={t('ux.tbDesc')}
      actions={tb.data && tb.data.rows.length > 0 && scope.can('fin.report.export')
        ? <ResponsiveTaskBar><Button type="button" variant="secondary" onClick={() => downloadTrialBalanceCsv(tb.data!)}>{t('ux.exportCsv')}</Button></ResponsiveTaskBar>
        : undefined}>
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
                <tr>
                  <th className="p-3">{t('ux.account')}</th>
                  <th className="p-3">{t('ux.openDrCr')}</th>
                  <th className="p-3">{t('ux.periodDrCr')}</th>
                  <th className="p-3">{t('ux.closeDrCr')}</th>
                  <th className="p-3">{t('ux.drilldown')}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-line">
                {tb.data.rows.map((r) => (
                  <tr key={r.accountId}>
                    <td className="p-3 font-medium">{r.accountCode} — {r.accountName}</td>
                    <td className="p-3 font-mono text-xs tabular-nums">{fmt(r.openingDebit)} / {fmt(r.openingCredit)}</td>
                    <td className="p-3 font-mono text-xs tabular-nums">{fmt(r.periodDebit)} / {fmt(r.periodCredit)}</td>
                    <td className="p-3 font-mono text-xs tabular-nums">{fmt(r.closingDebit)} / {fmt(r.closingCredit)}</td>
                    <td className="p-3">{scope.can('fin.journal.view') && scope.can('fin.report.drilldown') ? <Link className="underline" to={`${navBase}/finance/journals?${new URLSearchParams({ ledgerId: activeLedger, accountId: r.accountId, fromDate, toDate, state: 'posted' })}`}>{t('ux.drilldown')}</Link> : '—'}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot className="border-t border-line bg-muted font-mono text-xs font-semibold tabular-nums">
                <tr>
                  <td className="p-3">{t('ux.totals')} ({tb.data.currency} · {formatDate(tb.data.asOf, { locale: i18n.language })})</td>
                  <td className="p-3">{fmt(tb.data.totals.openingDebit)} / {fmt(tb.data.totals.openingCredit)}</td>
                  <td className="p-3">{fmt(tb.data.totals.periodDebit)} / {fmt(tb.data.totals.periodCredit)}</td>
                  <td className="p-3">{fmt(tb.data.totals.closingDebit)} / {fmt(tb.data.totals.closingCredit)}</td>
                  <td className="p-3">{balanced ? t('ux.balanced') : t('ux.unbalanced')}</td>
                </tr>
              </tfoot>
            </table>
          </div>
        ) : <EmptyState title={t('ux.tbEmpty')} />}
    </DocumentFrame>
  );
}
