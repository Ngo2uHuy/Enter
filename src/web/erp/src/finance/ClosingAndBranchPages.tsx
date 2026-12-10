import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { listClosing, listInterbranch, reconcileInterbranch, type InterbranchDto } from './extendedApi';

export function ClosingEntriesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const query = useQuery({ queryKey: scope.key('fin', 'closing'), queryFn: ({ signal }) => listClosing(base, signal), enabled: scope.can('fin.closing_entry.preview') });
  if (!scope.can('fin.closing_entry.preview')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.closingTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.closingDesc')}</p></div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((c) => <article key={c.id} className="p-4">
        <h2 className="font-medium">{c.closingKind} ({c.status})</h2><p className="text-xs text-fg-muted">Net result {c.netResult}</p>
      </article>)}</div> : <EmptyState title={t('finance.noClosing')} />}
  </section>;
}

export function BranchLedgersPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const query = useQuery({ queryKey: scope.key('fin', 'interbranch'), queryFn: ({ signal }) => listInterbranch(base, signal), enabled: scope.can('fin.branch_ledger.view') });
  const recMut = useMutation({ mutationFn: (x: InterbranchDto) => reconcileInterbranch(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'interbranch') }); } });
  if (!scope.can('fin.branch_ledger.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.branchTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.branchDesc')}</p></div>
    {recMut.isError ? <IamMutationError error={recMut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.txKind} · {x.amount} {x.currencyCode} ({x.status})</h2><p className="text-xs text-fg-muted">{x.postingDate} · {x.reconciled ? '136/336 reconciled' : 'unreconciled'}</p></div>
        {!x.reconciled && scope.can('fin.interbranch.approve') ? <Button pending={recMut.isPending} onClick={() => recMut.mutate(x)}>{t('finance.reconcileAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('finance.noInterbranch')} />}
  </section>;
}
