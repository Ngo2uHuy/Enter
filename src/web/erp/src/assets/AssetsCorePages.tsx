import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveDepPolicy, capitalizeFixedAsset, listDepPolicies, listFixedAssets, type DepreciationPolicyDto, type FixedAssetDto } from './api';

export function AssetRegisterPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('ast', 'items'), queryFn: ({ signal }) => listFixedAssets(base, signal), enabled: scope.can('ast.asset.view') });
  if (!scope.can('ast.asset.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('assets.registerTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('assets.registerDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((a) => <article key={a.id} className="p-4">
        <h2 className="font-medium">{a.assetCode} — {a.name} ({a.status})</h2>
        <p className="text-xs text-fg-muted">{a.assetGroup} · Cost {a.originalCost} · AccDep {a.accumulatedDepreciation} · Residual {a.residualValue} {a.currencyCode} · {a.usefulLifeMonths}m · {a.locationName ?? '—'}</p>
      </article>)}</div> : <EmptyState title={t('assets.empty')} />}
  </section>;
}

export function AssetCapitalizationPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const canView = scope.can('ast.capitalization.view') || scope.can('ast.asset.view');
  const q = useQuery({ queryKey: scope.key('ast', 'items'), queryFn: ({ signal }) => listFixedAssets(base, signal), enabled: canView });
  const capMut = useMutation({ mutationFn: (a: FixedAssetDto) => capitalizeFixedAsset(base, a, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('ast', 'items') }); } });
  if (!canView) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('assets.capTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('assets.capDesc')}</p></div>
    {capMut.error ? <IamMutationError error={capMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((a) => <article key={a.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{a.assetCode} — {a.name} ({a.status})</h2><p className="text-xs text-fg-muted">{a.capitalizationDate} · Cost {a.originalCost} {a.currencyCode}</p></div>
        {a.status === 'draft' && scope.can('ast.capitalization.approve') ? <Button pending={capMut.isPending} onClick={() => capMut.mutate(a)}>{t('assets.capitalizeAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('assets.empty')} />}
  </section>;
}

export function DepreciationPoliciesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('ast', 'policies'), queryFn: ({ signal }) => listDepPolicies(base, signal), enabled: scope.can('ast.depreciation.policy.view') });
  const appMut = useMutation({ mutationFn: (p: DepreciationPolicyDto) => approveDepPolicy(base, p, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('ast', 'policies') }); } });
  if (!scope.can('ast.depreciation.policy.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('assets.policiesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('assets.policiesDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((p) => <article key={p.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{p.code} — {p.name} ({p.status})</h2><p className="text-xs text-fg-muted">{p.method} · {p.usefulLifeMonths}m · Residual {p.residualRate} · {p.effectiveFrom}</p></div>
        {p.status === 'draft' && scope.can('ast.depreciation.policy.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(p)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('assets.empty')} />}
  </section>;
}
