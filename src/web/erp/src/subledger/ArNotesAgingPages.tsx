import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { getArAging, listArNotes } from './arApi';

export function ArNotesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('ar', 'notes'), queryFn: ({ signal }) => listArNotes(base, signal), enabled: scope.can('ar.note.view') });
  if (!scope.can('ar.note.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.arNotesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.arNotesDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.noteKind} · {x.amount} ({x.state})</h2><p className="text-xs text-fg-muted">{x.noteDate} · {x.reason}</p>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
  </section>;
}

export function ArAgingPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const [partyId, setPartyId] = useState('');
  const [asOf, setAsOf] = useState('2026-12-31');
  const q = useQuery({ queryKey: scope.key('ar', 'aging', partyId, asOf), queryFn: ({ signal }) => getArAging(base, partyId, asOf, signal), enabled: scope.can('ar.aging.view') && partyId.length === 36 });
  if (!scope.can('ar.aging.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.arAgingTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.arAgingDesc')}</p></div>
    <div className="grid gap-3 sm:grid-cols-2"><Field label="Party ID (UUID)"><Input value={partyId} onChange={(e) => setPartyId(e.target.value.trim())} /></Field><Field label="As-of"><Input value={asOf} onChange={(e) => setAsOf(e.target.value)} /></Field></div>
    {q.data ? <div className="rounded-surface border border-line bg-surface p-4 text-sm">Current: {q.data.current} · 1-30d: {q.data.days1To30} · 31-60d: {q.data.days31To60} · 61-90d: {q.data.days61To90} · &gt;90d: {q.data.over90} · <strong>Total: {q.data.totalOpen}</strong></div> : <EmptyState title={t('subledger.enterParty')} />}
  </section>;
}
