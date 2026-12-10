import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveStockAdjustment, listStockAdjustments, listStockTransfers, postStockAdjustment, receiveStockTransfer, shipStockTransfer, type StockAdjustmentDto, type StockTransferDto } from './api';
export { PhysicalCountsPage } from './PhysicalCountsPage';

export function StockTransfersPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('inv', 'transfers'), queryFn: ({ signal }) => listStockTransfers(base, signal), enabled: scope.can('inv.transfer.view') });
  const shipMut = useMutation({ mutationFn: (x: StockTransferDto) => shipStockTransfer(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('inv', 'transfers') }); } });
  const recMut = useMutation({ mutationFn: (x: StockTransferDto) => receiveStockTransfer(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('inv', 'transfers') }); } });
  if (!scope.can('inv.transfer.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('inventory.transfersTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('inventory.transfersDesc')}</p></div>
    {shipMut.error ? <IamMutationError error={shipMut.error} /> : null}
    {recMut.error ? <IamMutationError error={recMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.transferNo} ({x.status})</h2><p className="text-xs text-fg-muted">{x.transferDate} · Qty {x.quantity} · Cost {x.unitCost}</p></div>
        <div className="flex gap-2">
          {x.status === 'draft' && scope.can('inv.transfer.ship') ? <Button pending={shipMut.isPending} onClick={() => shipMut.mutate(x)}>{t('inventory.shipAction')}</Button> : null}
          {x.status === 'in_transit' && scope.can('inv.transfer.receive') ? <Button pending={recMut.isPending} onClick={() => recMut.mutate(x)}>{t('inventory.receiveAction')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('inventory.empty')} />}
  </section>;
}

export function StockAdjustmentsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('inv', 'adjustments'), queryFn: ({ signal }) => listStockAdjustments(base, signal), enabled: scope.can('inv.adjustment.view') });
  const appMut = useMutation({ mutationFn: (x: StockAdjustmentDto) => approveStockAdjustment(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('inv', 'adjustments') }); } });
  const postMut = useMutation({ mutationFn: (x: StockAdjustmentDto) => postStockAdjustment(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('inv', 'adjustments') }); } });
  if (!scope.can('inv.adjustment.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('inventory.adjustmentsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('inventory.adjustmentsDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {postMut.error ? <IamMutationError error={postMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.reasonCode} — {x.reason} ({x.status})</h2><p className="text-xs text-fg-muted">{x.adjustmentDate} · QtyDelta {x.quantityDelta} · ValueDelta {x.valueDelta}</p></div>
        <div className="flex gap-2">
          {x.status === 'draft' && scope.can('inv.adjustment.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
          {x.status === 'approved' && scope.can('inv.adjustment.post') ? <Button pending={postMut.isPending} onClick={() => postMut.mutate(x)}>{t('finance.postAction')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('inventory.empty')} />}
  </section>;
}
