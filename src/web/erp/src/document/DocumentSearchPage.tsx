import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { searchDocs } from './api';

export function DocumentSearchPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const [draft, setDraft] = useState('');
  const [term, setTerm] = useState('');
  const query = useQuery({ queryKey: scope.key('doc', 'search', term), queryFn: ({ signal }) => searchDocs(base, term, signal), enabled: scope.can('doc.search.query') && term.length > 0 });
  if (!scope.can('doc.search.query')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('documents.searchTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('documents.searchDesc')}</p></div>
    <form className="flex flex-wrap items-end gap-3" onSubmit={(e) => { e.preventDefault(); setTerm(draft.trim()); }}>
      <div className="min-w-64 flex-1"><Field label={t('documents.searchQuery')}><Input value={draft} onChange={(e) => setDraft(e.target.value)} /></Field></div>
      <Button type="submit" variant="primary" disabled={!draft.trim()}>{t('documents.searchAction')}</Button>
    </form>
    {!term ? <EmptyState title={t('documents.searchPrompt')} />
      : query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
        : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((h) => <article key={`${h.kind}-${h.id}`} className="p-4">
          <h2 className="font-medium">[{h.kind}] {h.title} ({h.classification})</h2>
          <p className="text-xs text-fg-muted">{h.entityType} · {h.snippet}</p>
        </article>)}</div> : <EmptyState title={t('documents.noSearchHits')} />}
  </section>;
}
