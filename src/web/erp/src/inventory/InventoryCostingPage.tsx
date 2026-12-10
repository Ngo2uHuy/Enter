import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveCostPolicy, listCostPolicies, listCostRuns, type CostBookPolicyDto } from './api';

export function InventoryCostingPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const pq = useQuery({ queryKey: scope.key('inv', 'cost-policies'), queryFn: ({ signal }) => listCostPolicies(base, signal), enabled: scope.can('inv.costing.view') });
  const rq = useQuery({ queryKey: scope.key('inv', 'cost-runs'), queryFn: ({ signal }) => listCostRuns(base, signal), enabled: scope.can('inv.costing.view') });
  const appMut = useMutation({ mutationFn: (p: CostBookPolicyDto) => approveCostPolicy(base, p, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('inv', 'cost-policies') }); } });
  if (!scope.can('inv.costing.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('inventory.costingTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('inventory.costingDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {pq.isPending ? <LoadingState /> : pq.isError ? <ErrorState problem={isApiError(pq.error) ? pq.error.toProblem() : null} onRetry={() => void pq.refetch()} />
      : pq.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{pq.data.items.map((p) => <article key={p.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{p.code} — {p.itemGroup} ({p.status})</h2><p className="text-xs text-fg-muted">{p.costingMethod} · Negative: {String(p.allowNegativeStock)} · {p.effectiveFrom}</p></div>
        {p.status === 'draft' && scope.can('inv.costing.configure') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(p)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('inventory.empty')} />}
    {rq.data?.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{rq.data.items.map((r) => <article key={r.id} className="p-4">
      <h2 className="font-medium">{r.periodKey} · {r.runKind} ({r.status})</h2><p className="text-xs text-fg-muted">{r.costingMethod} · Delta {r.adjustmentDelta}</p>
    </article>)}</div> : null}
  </section>;
}
