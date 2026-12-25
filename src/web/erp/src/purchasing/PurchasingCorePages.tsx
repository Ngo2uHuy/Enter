import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { PrintVoucherModal, type PrintVoucherData } from '../operations/PrintVoucherModal';
import { exportRowsToCsv } from '../operations/exportCsv';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approvePurchaseOrder, approveRequisition, listGoodsReceipts, listReceiptDocuments, listPurchaseOrders, listRequisitions, type PurchaseOrderDto, type PurchaseRequisitionDto } from './api';

export function RequisitionsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('pur', 'reqs'), queryFn: ({ signal }) => listRequisitions(base, signal), enabled: scope.can('pur.requisition.view') });
  const appMut = useMutation({ mutationFn: (x: PurchaseRequisitionDto) => approveRequisition(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('pur', 'reqs') }); } });
  if (!scope.can('pur.requisition.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('purchasing.reqsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('purchasing.reqsDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{x.requisitionNo} · {x.costCenterCode} ({x.status})</h2><p className="text-xs text-fg-muted">Qty {x.quantity} · Est {x.estimatedAmount} {x.currencyCode} · {x.reason}</p></div>
        {x.status === 'submitted' && scope.can('pur.requisition.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('purchasing.empty')} />}
  </section>;
}

export function PurchaseOrdersPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('pur', 'orders'), queryFn: ({ signal }) => listPurchaseOrders(base, signal), enabled: scope.can('pur.order.view') });
  const appMut = useMutation({ mutationFn: (x: PurchaseOrderDto) => approvePurchaseOrder(base, x, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('pur', 'orders') }); } });
  const [printDoc, setPrintDoc] = useState<PrintVoucherData | null>(null);
  if (!scope.can('pur.order.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('purchasing.ordersTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('purchasing.ordersDesc')}</p>{scope.can('pur.order.create') ? <Link className="text-accent underline" to="new">{t('purchasing.poEditorTitle')}</Link> : null}</div>
      {q.data?.items.length ? (
        <Button
          variant="secondary"
          onClick={() =>
            exportRowsToCsv(
              'don-mua-hang.csv',
              [
                { header: 'Số PO', value: (r) => r.poNo },
                { header: 'Ngày đặt', value: (r) => r.orderDate },
                { header: 'Số dòng', value: (r) => r.lines.length },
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
        <div><h2 className="font-medium">{x.poNo} rev.{x.revisionNo} ({x.status})</h2><p className="text-xs text-fg-muted">{x.orderDate} · {x.lines.length || t('purchasing.poLegacy')} {t('purchasing.poLines')} · {x.totalAmount} {x.currencyCode}</p>
          {x.lines.length ? <details className="mt-2 text-sm"><summary>{t('purchasing.poLines')}</summary>{x.lines.map((l) => <p key={l.id}>#{l.lineNo} · {l.itemCode} — {l.itemName} · {l.quantity} / {l.receivedQty} {l.baseUomCode} · {l.unitPrice} {x.currencyCode} · {l.deliveryDate}</p>)}</details> : null}
          {scope.can('pur.order.amend') ? <Link className="text-accent underline" to={`${x.id}/edit`}>{t('purchasing.poAmend')}</Link> : null}</div>
        <div className="flex flex-wrap items-center gap-2">
          <Button variant="secondary" onClick={() => setPrintDoc({
            formCode: 'Mẫu số ĐMH-01',
            title: 'ĐƠN ĐẶT MUA HÀNG (PURCHASE ORDER)',
            voucherNo: x.poNo,
            voucherDate: x.orderDate,
            status: x.status,
            meta: [
              { label: 'Phiên bản', value: `rev.${x.revisionNo}` },
              { label: 'Tiền tệ', value: x.currencyCode },
              { label: 'Số dòng hàng', value: String(x.lines.length || 1) },
            ],
            columns: [
              { key: 'code', label: 'Mã hàng' },
              { key: 'name', label: 'Tên hàng hóa' },
              { key: 'qty', label: 'Số lượng', align: 'right' },
              { key: 'price', label: `Đơn giá (${x.currencyCode})`, align: 'right' },
              { key: 'due', label: 'Ngày giao', align: 'center' },
            ],
            rows: x.lines.length > 0
              ? x.lines.map((l) => ({ code: l.itemCode, name: l.itemName, qty: `${l.quantity} ${l.baseUomCode}`, price: l.unitPrice, due: l.deliveryDate }))
              : [{ code: x.poNo, name: 'Đơn mua hàng tổng hợp', qty: '1', price: x.totalAmount, due: x.orderDate }],
            totals: [{ label: 'Tổng tiền đơn mua', value: `${x.totalAmount} ${x.currencyCode}` }],
            signatures: ['Người lập phiếu', 'Phụ trách mua hàng', 'Kế toán trưởng', 'Giám đốc'],
          })}>In phiếu</Button>
          {x.status === 'submitted' && scope.can('pur.order.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(x)}>{t('finance.approveAction')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('purchasing.empty')} />}
    <PrintVoucherModal voucher={printDoc} onClose={() => setPrintDoc(null)} />
  </section>;
}

export function GoodsReceiptsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('pur', 'receipts', 'standalone'), queryFn: ({ signal }) => listGoodsReceipts(base, signal, true), enabled: scope.can('pur.receipt.view') });
  const documents = useQuery({ queryKey: scope.key('pur', 'receipt-documents'), queryFn: ({ signal }) => listReceiptDocuments(base, signal), enabled: scope.can('pur.receipt.view') });
  if (!scope.can('pur.receipt.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('purchasing.receiptsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('purchasing.receiptsDesc')}</p></div>
    {documents.isPending ? <LoadingState /> : documents.isError ? <ErrorState problem={isApiError(documents.error) ? documents.error.toProblem() : null} onRetry={() => void documents.refetch()} />
      : documents.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{documents.data.items.map((d) => <article key={d.id} className="space-y-2 p-4">
        <h2 className="font-medium">{d.receiptNo} ({d.status}) · {d.lines.length} {t('purchasing.poLines')}</h2>
        <p className="text-sm">{d.receiptDate} · {d.totalAmount} {d.currencyCode}</p>
        <details><summary className="cursor-pointer text-sm">{t('purchasing.receiptDocumentLines')}</summary>{d.lines.map((line) => <p key={line.id} className="mt-1 text-xs text-fg-muted">#{line.documentLineNo} · {line.itemCode} — {line.itemName} · {line.receivedQuantity} {line.uomCode} × {line.conversionFactor} = {line.quantity} {line.baseUomCode} · {line.returnedQty} {line.baseUomCode} ({t('purchasing.receiptReturned')})</p>)}</details>
      </article>)}</div> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.receiptNo} ({x.status})</h2><p className="text-xs text-fg-muted">{x.receiptDate} · Qty {x.quantity} (Ret {x.returnedQty}) · UnitCost {x.unitCost}</p>
      </article>)}</div> : !documents.data?.items.length && !documents.isPending && !documents.isError ? <EmptyState title={t('purchasing.empty')} /> : null}
  </section>;
}
