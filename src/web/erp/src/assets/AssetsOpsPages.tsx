import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveAssetDisposal, listAssetDisposals, listDepreciationRuns, type AssetDisposalDto } from './api';

export function AssetDepreciationPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('ast', 'depreciation'), queryFn: ({ signal }) => listDepreciationRuns(base, signal), enabled: scope.can('ast.depreciation.view') });
  if (!scope.can('ast.depreciation.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('assets.depTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('assets.depDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((r) => <article key={r.id} className="p-4">
        <h2 className="font-medium">{r.periodKey} · {r.depreciationAmount} ({r.status})</h2>
        <p className="text-xs text-fg-muted">Asset {r.assetId}</p>
      </article>)}</div> : <EmptyState title={t('assets.empty')} />}
  </section>;
}

export function AssetDisposalsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('ast', 'disposals'), queryFn: ({ signal }) => listAssetDisposals(base, signal), enabled: scope.can('ast.disposal.view') });
  const appMut = useMutation({ mutationFn: (d: AssetDisposalDto) => approveAssetDisposal(base, d, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('ast', 'disposals') }); } });
  if (!scope.can('ast.disposal.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('assets.disposalsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('assets.disposalsDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((d) => <article key={d.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{d.disposalKind} · {d.disposalDate} ({d.status})</h2><p className="text-xs text-fg-muted">Proceeds {d.proceedsAmount} · Cost {d.disposalCost} · NBV {d.nbvAtDisposal} · Gain/Loss {d.gainLoss}{d.relatedParty ? ' · Related party' : ''}</p></div>
        {d.status === 'draft' && scope.can('ast.disposal.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(d)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('assets.empty')} />}
  </section>;
}
