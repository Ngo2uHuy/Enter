import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { listStockBalances, listStockMovements, listTransferDocs } from './api';
export { InventoryCostingPage } from './InventoryCostingPage';

export function StockOnHandPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('inv', 'stock'), queryFn: ({ signal }) => listStockBalances(base, signal), enabled: scope.can('inv.stock.view') });
  if (!scope.can('inv.stock.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('inventory.stockTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('inventory.stockDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((b) => <article key={`${b.warehouseId}-${b.itemId}`} className="p-4">
        <h2 className="font-medium">WH {b.warehouseId.slice(0, 8)} · Item {b.itemId.slice(0, 8)}</h2>
        <p className="text-xs text-fg-muted">OnHand {b.onHandQty} · Reserved {b.reservedQty} · Available {b.availableQty} · InTransit {b.inTransitQty}{b.totalValue !== null ? ` · Value ${b.totalValue} ${b.currencyCode} (Avg ${b.movingAvgCost})` : ' · [Value masked]'}</p>
      </article>)}</div> : <EmptyState title={t('inventory.empty')} />}
  </section>;
}

export function StockMovementsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('inv', 'movements'), queryFn: ({ signal }) => listStockMovements(base, signal), enabled: scope.can('inv.movement.view') });
  if (!scope.can('inv.movement.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('inventory.movementsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('inventory.movementsDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((m) => <article key={m.id} className="p-4">
        <h2 className="font-medium">{m.postingDate} #{m.seq} · {m.movementType} ({m.direction})</h2>
        <p className="text-xs text-fg-muted">Qty {m.quantity} · Unit {m.unitCost} · Total {m.totalCost} {m.currencyCode} · {m.sourceType}</p>
      </article>)}</div> : <EmptyState title={t('inventory.empty')} />}
  </section>;
}

export function TransferDocsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('inv', 'tdocs'), queryFn: ({ signal }) => listTransferDocs(base, signal), enabled: scope.can('inv.transfer_doc.view') });
  if (!scope.can('inv.transfer_doc.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('inventory.transferDocsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('inventory.transferDocsDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((d) => <article key={d.id} className="p-4">
        <h2 className="font-medium">{d.seriesCode} · {d.documentNo ?? d.requestRef} ({d.status})</h2><p className="text-xs text-fg-muted">{d.transportInfo}</p>
      </article>)}</div> : <EmptyState title={t('inventory.empty')} />}
  </section>;
}
