import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { getJournal, listJournals } from './extendedApi';

export function JournalsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const [params, setParams] = useSearchParams();
  const [expanded, setExpanded] = useState<string | null>(null);
  const filters = { ledgerId: params.get('ledgerId') ?? undefined, accountId: params.get('accountId') ?? undefined,
    fromDate: params.get('fromDate') ?? undefined, toDate: params.get('toDate') ?? undefined,
    state: params.get('state') ?? undefined, cursor: params.get('cursor') ?? undefined };
  const query = useQuery({ queryKey: scope.key('fin', 'journals', filters), queryFn: ({ signal }) => listJournals(base, signal, filters), enabled: scope.can('fin.journal.view') });
  const selectedId = query.data?.items.some((j) => j.id === expanded) ? expanded : null;
  const detail = useQuery({ queryKey: scope.key('fin', 'journal', selectedId), queryFn: ({ signal }) => getJournal(base, selectedId!, signal), enabled: scope.can('fin.journal.view') && Boolean(selectedId) });
  if (!scope.can('fin.journal.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.journalsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.journalsDesc')}</p></div>
    {filters.accountId ? <p className="text-sm text-fg-muted">{t('ux.journalFilter')}: {filters.accountId} · {filters.fromDate} → {filters.toDate}</p> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((j) => <article key={j.id} className="p-4">
        <h2 className="font-medium">{j.documentNumber ?? j.id.slice(0, 8)} — {j.description} ({j.state})</h2>
        <p className="text-xs text-fg-muted">{j.journalType} · {j.postingDate} · Dr {j.totalDebit}</p>
        <Button variant="secondary" aria-expanded={selectedId === j.id} onClick={() => setExpanded(selectedId === j.id ? null : j.id)}>{t('ux.journalDetail')}</Button>
        {selectedId === j.id ? detail.isPending ? <LoadingState /> : detail.isError ? <ErrorState problem={isApiError(detail.error) ? detail.error.toProblem() : null} onRetry={() => void detail.refetch()} /> : detail.data ? <div className="mt-3 space-y-3">
          <p>{detail.data.reference} · {detail.data.currency} · {detail.data.totalDebit} / {detail.data.totalCredit}</p>
          <table className="w-full text-left text-sm"><thead><tr><th>{t('ux.account')}</th><th>{t('ux.debit')}</th><th>{t('ux.credit')}</th></tr></thead><tbody>
            {detail.data.lines.map((line) => <tr key={line.lineNo} className={line.accountId === filters.accountId ? 'bg-muted' : ''}><td>{line.accountCode} — {line.description}</td><td>{line.debit}</td><td>{line.credit}</td></tr>)}
          </tbody></table>
          <h3 className="font-medium">{t('ux.journalSources')}</h3>
          {detail.data.sources.length ? <ul>{detail.data.sources.map((source) => <li key={`${source.sourceType}:${source.sourceId}:${source.sourceVersion}:${source.postingPurpose}`}>{source.sourceType} · {source.sourceId} v{source.sourceVersion} · {source.postingPurpose}</li>)}</ul> : <p>{t('ux.journalNoSource')}</p>}
        </div> : null : null}
      </article>)}</div> : <EmptyState title={t('finance.noJournals')} />}
    {query.data?.nextCursor ? <Button variant="secondary" onClick={() => { const next = new URLSearchParams(params); next.set('cursor', query.data.nextCursor!); setParams(next); }}>{t('ux.nextPage')}</Button> : null}
    {filters.cursor ? <Button variant="secondary" onClick={() => { const first = new URLSearchParams(params); first.delete('cursor'); setParams(first); }}>{t('ux.firstPage')}</Button> : null}
  </section>;
}
