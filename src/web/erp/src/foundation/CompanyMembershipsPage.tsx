import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { listCompanyMembers } from './api';

export function CompanyMembershipsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const [after, setAfter] = useState<string>();
  const query = useQuery({ queryKey: scope.key('fnd', 'memberships', after), queryFn: ({ signal }) => listCompanyMembers(companyBasePath(scope.tenantId, scope.companyId), after, signal), enabled: scope.can('fnd.membership.view') });
  if (!scope.can('fnd.membership.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-5xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('foundation.membersTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('foundation.membersDesc')}</p></div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((m) => <article key={m.membershipId} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{m.displayName}</h2><p className="text-xs text-fg-muted">{m.userId}</p></div>
        <div className="flex flex-wrap gap-1">{m.roleCodes.map((r) => <span key={r} className="rounded-control bg-accent-soft px-2 py-1 text-xs text-accent">{r}</span>)}</div>
      </article>)}</div> : <EmptyState title={t('foundation.noMembers')} />}
    {query.data ? <div className="flex gap-2">{after ? <Button onClick={() => setAfter(undefined)}>{t('iam.firstPage')}</Button> : null}{query.data.nextCursor ? <Button onClick={() => setAfter(query.data.nextCursor ?? undefined)}>{t('iam.nextPage')}</Button> : null}</div> : null}
  </section>;
}
