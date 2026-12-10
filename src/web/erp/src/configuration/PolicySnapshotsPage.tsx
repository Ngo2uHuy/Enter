import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { EmptyState, ErrorState, LoadingState, PermissionDeniedState, formatDate } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { listSnapshots } from './api';

export function PolicySnapshotsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const query = useQuery({ queryKey: scope.key('cfg', 'snapshots'), queryFn: ({ signal }) => listSnapshots(companyBasePath(scope.tenantId, scope.companyId), signal), enabled: scope.can('cfg.snapshot.view') });
  if (!scope.can('cfg.snapshot.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('configuration.snapshotsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('configuration.snapshotsDesc')}</p></div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((s) => <article key={s.id} className="space-y-1 p-4">
        <h2 className="font-medium">{s.documentType} · {s.documentId}</h2>
        <p className="break-all font-mono text-xs text-fg-muted">SHA-256: {s.snapshotHash}</p>
        <p className="text-xs text-fg-muted">{formatDate(s.createdAt, { locale: i18n.language, withTime: true })}</p>
      </article>)}</div> : <EmptyState title={t('configuration.noSnapshots')} />}
  </section>;
}
