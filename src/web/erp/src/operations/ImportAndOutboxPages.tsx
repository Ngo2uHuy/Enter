import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { commitImportJob, listImportJobs, listOutbox, type ImportJobDto } from './api';

export function DataImportsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: ['t', scope.tenantId, 'int', 'imports'], queryFn: ({ signal }) => listImportJobs(base, signal), enabled: scope.can('int.import.view') });
  const cMut = useMutation({ mutationFn: (x: ImportJobDto) => commitImportJob(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: ['t', scope.tenantId, 'int', 'imports'] }); } });
  if (!scope.can('int.import.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('ops.importsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('ops.importsDesc')}</p></div>
    {cMut.error ? <IamMutationError error={cMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.entityType} · {x.sourceFilename} ({x.status})</h2><p className="text-xs text-fg-muted">Rows {x.totalRows} · Errors {x.errorRows} · SHA256 {x.sourceSha256.slice(0, 12)}</p></div>
        {x.status === 'dry_run_ok' && x.errorRows === 0 && scope.can('int.import.commit') ? <Button pending={cMut.isPending} onClick={() => cMut.mutate(x)}>{t('ops.commitImportAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('ops.empty')} />}
  </section>;
}

export function EventOutboxPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = tenantBasePath(scope.tenantId);
  const q = useQuery({ queryKey: ['t', scope.tenantId, 'int', 'outbox'], queryFn: ({ signal }) => listOutbox(base, signal), enabled: scope.can('int.outbox.view') });
  if (!scope.can('int.outbox.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('ops.outboxTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('ops.outboxDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.eventId} className="p-4">
        <h2 className="font-medium">{x.eventType} ({x.status})</h2><p className="text-xs text-fg-muted">Stream {x.streamId} · Attempts {x.attempts} · {x.createdAt}</p>
      </article>)}</div> : <EmptyState title={t('ops.empty')} />}
  </section>;
}
