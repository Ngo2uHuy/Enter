import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, ErrorState, Field, Input, LoadingState, Notice, PermissionDeniedState, ResponsiveTaskBar } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { getPurchaseOrder, getReceiptOptions, listReceivablePurchaseOrders, postGoodsReceipt, previewGoodsReceipt, type PostGoodsReceiptRequest, type ReceiptPreviewRequest } from './api';
import { listWarehouses } from '../foundation/api';
import { useDirtyGuard } from '../context/DirtyGuard';

const selectClass = 'w-full rounded-control border border-line bg-surface p-2';
type ReceiptIntent = { body: PostGoodsReceiptRequest; key: string };

/** UX-02 (/purchasing/receipts/new): nhận hàng từ PO kiểm tolerance & SOD-09; GRNI không tự lập hóa đơn AP (Q6). */
export function NewGoodsReceiptPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const warehouses = useQuery({ queryKey: scope.key('fnd', 'warehouses'), queryFn: ({ signal }) => listWarehouses(base, signal), enabled: scope.can('fnd.warehouse.view') });
  const [searchDraft, setSearchDraft] = useState('');
  const [search, setSearch] = useState('');
  const [receiptNo, setReceiptNo] = useState('');
  const [poId, setPoId] = useState('');
  const [poLineId, setPoLineId] = useState('');
  const [warehouseId, setWarehouseId] = useState('');
  const [uomId, setUomId] = useState('');
  const [quantity, setQuantity] = useState('');
  const [receiptDate, setReceiptDate] = useState('');
  const [postedNo, setPostedNo] = useState<string | null>(null);
  const lookupAccess = scope.can('pur.receipt.post') && scope.can('pur.order.view');
  const poQuery = useQuery({ queryKey: scope.key('pur', 'receivable', search), queryFn: ({ signal }) => listReceivablePurchaseOrders(base, search, signal), enabled: lookupAccess });
  const orderDetail = useQuery({ queryKey: scope.key('pur', 'order', poId), queryFn: ({ signal }) => getPurchaseOrder(base, poId, signal), enabled: lookupAccess && Boolean(poId), refetchOnWindowFocus: false });
  const sourceReady = Boolean(orderDetail.data && (orderDetail.data.lines.length === 0 || poLineId));
  const options = useQuery({ queryKey: scope.key('pur', 'receipt-options', poId, poLineId), queryFn: ({ signal }) => getReceiptOptions(base, poId, signal, poLineId || undefined), enabled: lookupAccess && sourceReady, refetchOnWindowFocus: false });
  const preview = useMutation({ mutationFn: (body: ReceiptPreviewRequest) => previewGoodsReceipt(base, body), retry: false });

  const mut = useMutation({
    mutationFn: (intent: ReceiptIntent) => postGoodsReceipt(base, intent.body, intent.key),
    retry: false,
    onSuccess: (res) => {
      key.rotate();
      setPostedNo(res.receiptNo);
      void client.invalidateQueries({ queryKey: scope.key('pur', 'receipts') });
      void client.invalidateQueries({ queryKey: scope.key('pur', 'orders') });
      void client.invalidateQueries({ queryKey: scope.key('pur', 'receivable') });
      void client.invalidateQueries({ queryKey: scope.key('pur', 'receipt-options', poId) });
      void client.invalidateQueries({ queryKey: scope.key('pur', 'order', poId) });
      void client.invalidateQueries({ queryKey: scope.key('inv') });
      void client.invalidateQueries({ queryKey: scope.key('fin') });
    },
  });
  const uncertain = isUncertainMutationOutcome(mut.error);
  const locked = mut.isPending || uncertain || Boolean(postedNo);
  useDirtyGuard(!postedNo && Boolean(receiptNo || poId || warehouseId || quantity || receiptDate), mut.isPending || uncertain);
  const change = (update: () => void) => { key.rotate(); mut.reset(); preview.reset(); update(); };

  if (!scope.can('pur.receipt.post')) return <PermissionDeniedState />;
  const selectedPo = orderDetail.data;
  const selectedLine = options.data?.line;
  const choices = [...(poQuery.data?.items ?? [])];
  if (selectedPo && !choices.some((p) => p.id === selectedPo.id)) choices.unshift(selectedPo);
  const result = preview.data;
  const selectedUom = options.data?.uoms.find((u) => u.uomId === uomId);
  const hasPreview = Boolean(result && selectedPo && result.poId === poId && result.poVersion === selectedPo.version
    && result.poLineId === (selectedLine?.id ?? null)
    && result.uom.uomId === uomId && result.uom.policyVersion === selectedUom?.policyVersion
    && preview.variables?.quantity === quantity && preview.variables?.receiptDate === receiptDate);
  const valid = hasPreview && !result?.exceedsTolerance && Boolean(receiptNo.trim()
    && warehouses.data?.items.some((w) => w.id === warehouseId && w.state === 'active'));
  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    if (mut.isPending || postedNo) return;
    if (uncertain && mut.variables) { mut.mutate(mut.variables); return; }
    if (!valid || !result) return;
    mut.mutate({ key: key.get(), body: { receiptNo, poId, warehouseId, quantity, receiptDate, uomId,
      expectedPoVersion: result.poVersion, expectedUomPolicy: result.uom.policyVersion, poLineId: result.poLineId } });
  };
  const runPreview = () => {
    if (locked || preview.isPending || !selectedPo || !options.data || !uomId || !quantity || !receiptDate) return;
    preview.mutate({ poId, uomId, quantity, receiptDate, poVersion: selectedPo.version, poLineId: options.data.line?.id ?? null });
  };

  return (
    <DocumentFrame title={t('ux.grNewTitle')} documentNumber={postedNo ?? receiptNo} status={postedNo ? 'posted' : 'draft'} subtitle={t('ux.grNewDesc')}>
      <Notice tone="info" title={t('ux.grniNoticeTitle')}>{t('ux.grniNoticeDesc')}</Notice>
      {mut.error ? <IamMutationError error={mut.error} /> : null}
      {uncertain ? <Notice tone="warning" title={t('ux.receiptUnknown')} /> : null}
      {preview.error ? <ErrorState problem={isApiError(preview.error) ? preview.error.toProblem() : null} onRetry={runPreview} /> : null}
      {!scope.can('pur.order.view') || !scope.can('fnd.warehouse.view') ? <Notice tone="warning" title={t('ux.receiptLookupPermission')} /> : null}
      {scope.can('pur.order.view') && poQuery.isPending ? <LoadingState /> : poQuery.isError ? <ErrorState problem={isApiError(poQuery.error) ? poQuery.error.toProblem() : null} onRetry={() => void poQuery.refetch()} /> : null}
      {warehouses.isError ? <ErrorState problem={isApiError(warehouses.error) ? warehouses.error.toProblem() : null} onRetry={() => void warehouses.refetch()} /> : null}
      {scope.can('fnd.warehouse.view') && warehouses.isPending ? <LoadingState /> : null}
      {poId && orderDetail.isPending ? <LoadingState /> : orderDetail.isError ? <ErrorState problem={isApiError(orderDetail.error) ? orderDetail.error.toProblem() : null} onRetry={() => void orderDetail.refetch()} /> : null}
      {sourceReady && options.isPending ? <LoadingState /> : options.isError ? <ErrorState problem={isApiError(options.error) ? options.error.toProblem() : null} onRetry={() => void options.refetch()} /> : null}
      {selectedPo && options.data ? <div className="rounded-surface border border-line bg-surface p-4 text-sm" aria-live="polite">
        <p>{selectedPo.poNo} · {options.data.itemCode} — {options.data.itemName} · v{selectedPo.version}</p>
        <p>{t('ux.receiptOrdered')}: {selectedLine?.quantity ?? selectedPo.quantity} · {t('ux.receiptReceived')}: {selectedLine?.receivedQty ?? selectedPo.receivedQty} · {options.data.uoms[0]?.baseUomCode}</p>
        <p>{t('ux.receiptTolerance')}: {selectedPo.tolerancePct} ({t('ux.receiptToleranceRatio')})</p>
      </div> : null}
      {hasPreview && result ? <section className="space-y-2 rounded-surface border border-line bg-surface p-4 text-sm" aria-live="polite" aria-label={t('ux.receiptPreview')}>
        <p>{result.receivedQuantity} {result.uom.uomCode} × {result.uom.conversionFactor} = {result.baseQuantity} {result.uom.baseUomCode}</p>
        <p>{t('ux.receiptRemaining')}: {result.remainingQuantity} · {t('ux.receiptMaximum')}: {result.maximumQuantity} {result.uom.baseUomCode}</p>
        <p>{t('ux.receiptAfter')}: {result.afterReceiptQuantity} {result.uom.baseUomCode}</p>
        <p>{t('ux.receiptEstimate')}: {result.estimatedAmount} {result.currencyCode}</p>
        <Notice tone={result.exceedsTolerance || result.exceedsOrdered ? 'warning' : 'info'} title={t(result.exceedsTolerance ? 'ux.receiptOverTolerance' : result.exceedsOrdered ? 'ux.receiptAboveOrder' : result.isPartial ? 'ux.receiptPartial' : 'ux.receiptFull')} />
      </section> : null}
      {!postedNo ? <fieldset disabled={locked || preview.isPending} className="flex flex-wrap items-end gap-3">
        <Field label={t('ux.receiptPoSearch')}><Input maxLength={80} value={searchDraft} onChange={(e) => setSearchDraft(e.target.value)} /></Field>
        <Button type="button" variant="secondary" onClick={() => setSearch(searchDraft.trim())}>{t('ux.receiptSearch')}</Button>
        <Button type="button" variant="secondary" onClick={() => { change(() => {}); if (poId) void orderDetail.refetch(); if (sourceReady) void options.refetch(); void poQuery.refetch(); }}>{t('ux.receiptRefresh')}</Button>
        <p className="text-xs text-fg-muted">{t('ux.receiptSearchHint')}</p>
      </fieldset> : null}
      <form onSubmit={onSubmit} className="space-y-4 rounded-surface border border-line bg-surface p-5">
        <fieldset disabled={locked || preview.isPending} className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <Field label={t('ux.receiptNo')} required><Input required maxLength={64} value={receiptNo} onChange={(e) => change(() => setReceiptNo(e.target.value))} /></Field>
          <Field label={t('ux.poId')} required><select required className={selectClass} value={poId} onChange={(e) => change(() => { setPoId(e.target.value); setPoLineId(''); setUomId(''); })}><option value="">{t('ux.choosePurchaseOrder')}</option>{choices.map((p) => <option key={p.id} value={p.id}>{p.poNo} · {p.lines.length || t('purchasing.poLegacy')} {t('purchasing.poLines')}</option>)}</select></Field>
          {selectedPo?.lines.length ? <Field label={t('purchasing.poSourceLine')} required><select required className={selectClass} value={poLineId} onChange={(e) => change(() => { setPoLineId(e.target.value); setUomId(''); })}><option value="">{t('purchasing.poChooseLine')}</option>{selectedPo.lines.map((l) => <option key={l.id} value={l.id}>#{l.lineNo} · {l.itemCode} · {l.quantity} / {l.receivedQty} {l.baseUomCode} · {l.deliveryDate}</option>)}</select></Field> : null}
          <Field label={t('ux.warehouseId')} required><select required className="rounded-control border border-line bg-surface p-2" value={warehouseId} onChange={(e) => change(() => setWarehouseId(e.target.value))}><option value="">{t('ux.chooseWarehouse')}</option>{warehouses.data?.items.filter((w) => w.state === 'active').map((w) => <option key={w.id} value={w.id}>{w.code} — {w.name}</option>)}</select></Field>
          <Field label={t('ux.receiptUom')} required><select required className={selectClass} value={uomId} onChange={(e) => change(() => setUomId(e.target.value))}><option value="">{t('ux.receiptChooseUom')}</option>{options.data?.uoms.map((u) => <option key={u.uomId} value={u.uomId}>{u.uomCode} · × {u.conversionFactor} {u.baseUomCode}</option>)}</select></Field>
          <Field label={t('ux.quantity')} required><Input required inputMode="decimal" maxLength={29} aria-invalid={hasPreview && result?.exceedsTolerance} value={quantity} onChange={(e) => change(() => setQuantity(e.target.value))} /></Field>
          <Field label={t('ux.receiptDate')} required><Input required type="date" value={receiptDate} onChange={(e) => change(() => setReceiptDate(e.target.value))} /></Field>
        </fieldset>
        <ResponsiveTaskBar>
          <Button type="button" variant="secondary" pending={preview.isPending} disabled={locked || !options.data || !uomId || !quantity || !receiptDate} onClick={runPreview}>{t('ux.receiptPreview')}</Button>
          <Button type="submit" formNoValidate={uncertain} pending={mut.isPending} disabled={(!valid && !uncertain) || Boolean(postedNo) || preview.isPending}>{t(uncertain ? 'ux.receiptRetry' : 'ux.postReceipt')}</Button>
        </ResponsiveTaskBar>
      </form>
    </DocumentFrame>
  );
}
