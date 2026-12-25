import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { PrintVoucherModal, type PrintVoucherData } from '../operations/PrintVoucherModal';
import { exportRowsToCsv } from '../operations/exportCsv';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveSalesOrder, approveSalesQuote, listSalesOrders, listSalesQuotes, type SalesOrderDto, type SalesQuoteDto } from './api';
export { PriceListsPage } from './PriceListsPage';

export function SalesQuotesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('sal', 'quotes'), queryFn: ({ signal }) => listSalesQuotes(base, signal), enabled: scope.can('sal.quote.view') });
  const appMut = useMutation({ mutationFn: (x: SalesQuoteDto) => approveSalesQuote(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('sal', 'quotes') }); } });
  if (!scope.can('sal.quote.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('sales.quotesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('sales.quotesDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.quoteNo} rev.{x.revisionNo} ({x.status})</h2><p className="text-xs text-fg-muted">Qty {x.quantity} · Total {x.totalAmount} {x.currencyCode} · Valid until {x.validUntil}</p></div>
        {x.status === 'submitted' && scope.can('sal.quote.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('sales.empty')} />}
  </section>;
}

export function SalesOrdersPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('sal', 'orders'), queryFn: ({ signal }) => listSalesOrders(base, signal), enabled: scope.can('sal.order.view') });
  const appMut = useMutation({ mutationFn: (x: SalesOrderDto) => approveSalesOrder(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('sal', 'orders') }); } });
  const [printDoc, setPrintDoc] = useState<PrintVoucherData | null>(null);
  if (!scope.can('sal.order.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('sales.ordersTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('sales.ordersDesc')}</p></div>
      {q.data?.items.length ? (
        <Button
          variant="secondary"
          onClick={() =>
            exportRowsToCsv(
              'don-ban-hang.csv',
              [
                { header: 'Số đơn', value: (r) => r.orderNo },
                { header: 'Ngày đơn', value: (r) => r.orderDate },
                { header: 'SL đặt', value: (r) => r.quantity },
                { header: 'Đã giao', value: (r) => r.deliveredQty },
                { header: 'Còn lại', value: (r) => r.remainingQty },
                { header: 'Tổng tiền', value: (r) => r.totalAmount },
                { header: 'Tiền tệ', value: (r) => r.currencyCode },
                { header: 'Trạng thái', value: (r) => r.status },
              ],
              q.data.items,
            )
          }
        >
          Xuất Excel (CSV)
        </Button>
      ) : null}
    </div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.orderNo} rev.{x.revisionNo} ({x.status})</h2><p className="text-xs text-fg-muted">{x.orderDate} · Ord {x.quantity} · Deliv {x.deliveredQty} · Backorder {x.remainingQty} · Total {x.totalAmount} {x.currencyCode}</p></div>
        <div className="flex flex-wrap items-center gap-2">
          <Button variant="secondary" onClick={() => setPrintDoc({
            formCode: 'Mẫu số ĐBH-01',
            title: 'ĐƠN ĐẶT BÁN HÀNG (SALES ORDER)',
            voucherNo: x.orderNo,
            voucherDate: x.orderDate,
            status: x.status,
            meta: [
              { label: 'Phiên bản', value: `rev.${x.revisionNo}` },
              { label: 'Tiền tệ', value: x.currencyCode },
              { label: 'Tổng SL đặt', value: x.quantity },
              { label: 'SL đã giao / còn lại', value: `${x.deliveredQty} / ${x.remainingQty}` },
            ],
            columns: [
              { key: 'desc', label: 'Nội dung đơn hàng' },
              { key: 'qty', label: 'SL đặt', align: 'right' },
              { key: 'deliv', label: 'Đã giao', align: 'right' },
              { key: 'total', label: `Thành tiền (${x.currencyCode})`, align: 'right' },
            ],
            rows: [{ desc: `Đơn bán hàng ${x.orderNo}`, qty: x.quantity, deliv: x.deliveredQty, total: x.totalAmount }],
            totals: [{ label: 'Tổng giá trị đơn hàng', value: `${x.totalAmount} ${x.currencyCode}` }],
            signatures: ['Người lập phiếu', 'Kinh doanh', 'Kế toán trưởng', 'Giám đốc'],
          })}>In phiếu</Button>
          <Link className="text-accent underline text-sm" to={`new?orderId=${x.id}`}>{t('ux.soOpen')}</Link>
          {x.status === 'submitted' && scope.can('sal.order.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('sales.empty')} />}
    <PrintVoucherModal voucher={printDoc} onClose={() => setPrintDoc(null)} />
  </section>;
}
