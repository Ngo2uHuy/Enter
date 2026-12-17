import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, ErrorState, Field, Input, LoadingState, Notice, PermissionDeniedState, ResponsiveTaskBar } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { useDirtyGuard } from '../context/DirtyGuard';
import { listWarehouses } from '../foundation/api';
import { getReceiptDocumentOptions, listReceivablePurchaseOrders, postReceiptDocument, previewReceiptDocument,
  type PostReceiptDocumentRequest, type ReceiptDocumentDto, type ReceiptDocumentPreviewRequest } from './api';

const selectClass = 'w-full rounded-control border border-line bg-surface p-2';
type Selection = { uomId: string; quantity: string };
type Intent = { body: PostReceiptDocumentRequest; key: string };
function remaining(ordered: string, received: string): string {
  const units = (value: string): bigint | null => {
    if (!/^\d{1,20}(?:\.\d{1,8})?$/.test(value)) return null;
    const [whole = '0', fraction = ''] = value.split('.');
    return BigInt(whole) * 100000000n + BigInt(fraction.padEnd(8, '0'));
  };
  const a = units(ordered), b = units(received);
  if (a === null || b === null || a <= b) return '';
  const value = a - b, fraction = (value % 100000000n).toString().padStart(8, '0').replace(/0+$/, '');
  return `${value / 100000000n}${fraction ? `.${fraction}` : ''}`;
}

/** UX-02/PUR-04: one document, selected source lines, one authoritative preview and atomic posting. */
export function NewGoodsReceiptPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [searchDraft, setSearchDraft] = useState('');
  const [search, setSearch] = useState('');
  const [receiptNo, setReceiptNo] = useState('');
  const [poId, setPoId] = useState('');
  const [warehouseId, setWarehouseId] = useState('');
  const [receiptDate, setReceiptDate] = useState('');
  const [selected, setSelected] = useState<Record<string, Selection>>({});
  const [posted, setPosted] = useState<ReceiptDocumentDto | null>(null);
  const lookupAccess = scope.can('pur.receipt.post') && scope.can('pur.order.view');
  const poQuery = useQuery({ queryKey: scope.key('pur', 'receivable', search), queryFn: ({ signal }) => listReceivablePurchaseOrders(base, search, signal), enabled: lookupAccess });
  const options = useQuery({ queryKey: scope.key('pur', 'document-options', poId), queryFn: ({ signal }) => getReceiptDocumentOptions(base, poId, signal), enabled: lookupAccess && Boolean(poId), refetchOnWindowFocus: false });
  const warehouses = useQuery({ queryKey: scope.key('fnd', 'warehouses'), queryFn: ({ signal }) => listWarehouses(base, signal), enabled: scope.can('fnd.warehouse.view') });
  const preview = useMutation({ mutationFn: (body: ReceiptDocumentPreviewRequest) => previewReceiptDocument(base, body), retry: false });
  const mut = useMutation({ mutationFn: (intent: Intent) => postReceiptDocument(base, intent.body, intent.key), retry: false,
    onSuccess: (document) => {
      key.rotate(); setPosted(document);
      client.setQueryData(scope.key('pur', 'receipt-document', document.id), document);
      for (const part of ['receipts', 'receipt-documents', 'orders', 'receivable', 'document-options', 'order'])
        void client.invalidateQueries({ queryKey: scope.key('pur', part) });
      void client.invalidateQueries({ queryKey: scope.key('inv') });
      void client.invalidateQueries({ queryKey: scope.key('fin') });
    } });
  const uncertain = isUncertainMutationOutcome(mut.error);
  const locked = mut.isPending || uncertain || Boolean(posted);
  useDirtyGuard(!posted && Boolean(receiptNo || poId || warehouseId || receiptDate || Object.keys(selected).length), mut.isPending || uncertain);
  const change = (update: () => void) => { key.rotate(); mut.reset(); preview.reset(); update(); };
  const order = options.data?.order;
  const sources = order ? order.lines.length ? order.lines.map((line) => ({ key: line.id, id: line.id as string | null, lineNo: line.lineNo,
    itemCode: line.itemCode, itemName: line.itemName, quantity: line.quantity, receivedQty: line.receivedQty, uomCode: line.baseUomCode, date: line.deliveryDate }))
    : [{ key: 'legacy', id: null, lineNo: 1, itemCode: options.data?.sources[0]?.itemCode ?? '', itemName: options.data?.sources[0]?.itemName ?? '',
      quantity: order.quantity, receivedQty: order.receivedQty, uomCode: options.data?.sources[0]?.uoms[0]?.baseUomCode ?? '', date: order.orderDate }] : [];
  const payload = sources.filter((s) => selected[s.key]).map((s) => {
    const chosen = selected[s.key]!;
    const policy = options.data?.sources.find((x) => x.poLineId === s.id)?.uoms.find((u) => u.uomId === chosen.uomId);
    return { poLineId: s.id, quantity: chosen.quantity, uomId: chosen.uomId, expectedUomPolicy: policy?.policyVersion };
  });
  const staleSelection = payload.length !== Object.keys(selected).length;
  const warehouseActive = warehouses.data?.items.some((w) => w.id === warehouseId && w.state === 'active');
  const canPreview = Boolean(order && warehouseActive && receiptDate && payload.length && !staleSelection
    && payload.every((l) => l.uomId && l.quantity && l.expectedUomPolicy));
  const result = preview.data;
  const hasPreview = Boolean(result && order && result.poId === poId && result.poVersion === order.version
    && result.warehouseId === warehouseId && result.receiptDate === receiptDate && JSON.stringify(preview.variables?.lines) === JSON.stringify(payload));
  const canPost = canPreview && hasPreview && Boolean(receiptNo.trim()) && !result?.lines.some((l) => l.exceedsTolerance);
  const runPreview = () => {
    if (!canPreview || locked || preview.isPending || !order) return;
    preview.mutate({ poId, warehouseId, receiptDate, poVersion: order.version, lines: payload });
  };
  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (mut.isPending || posted) return;
    if (uncertain && mut.variables) { mut.mutate(mut.variables); return; }
    if (!canPost || !result) return;
    mut.mutate({ key: key.get(), body: { receiptNo, poId, warehouseId, receiptDate, expectedPoVersion: result.poVersion,
      lines: result.lines.map((line) => ({ poLineId: line.poLineId, uomId: line.uom.uomId, quantity: line.receivedQuantity, expectedUomPolicy: line.uom.policyVersion })) } });
  };
  const chooseRemaining = () => change(() => {
    const choices: Record<string, Selection> = {};
    for (const source of sources) {
      const policy = options.data?.sources.find((s) => s.poLineId === source.id)?.uoms.find((u) => u.uomId === u.baseUomId);
      const quantity = remaining(source.quantity, source.receivedQty);
      if (policy && quantity) choices[source.key] = { uomId: policy.uomId, quantity };
    }
    setSelected(choices);
  });
  const orders = [...(poQuery.data?.items ?? [])];
  if (order && !orders.some((p) => p.id === order.id)) orders.unshift(order);
  if (!scope.can('pur.receipt.post')) return <PermissionDeniedState />;
  return <DocumentFrame title={t('ux.grNewTitle')} documentNumber={posted?.receiptNo ?? receiptNo} status={posted ? 'posted' : 'draft'} subtitle={t('purchasing.receiptDocumentDesc')}>
    <Notice tone="info" title={t('ux.grniNoticeTitle')}>{t('ux.grniNoticeDesc')}</Notice>
    {mut.error ? <IamMutationError error={mut.error} /> : null}
    {uncertain ? <Notice tone="warning" title={t('ux.receiptUnknown')} /> : null}
    {preview.error ? <ErrorState problem={isApiError(preview.error) ? preview.error.toProblem() : null} onRetry={runPreview} /> : null}
    {!lookupAccess || !scope.can('fnd.warehouse.view') ? <Notice tone="warning" title={t('ux.receiptLookupPermission')} /> : null}
    {[(lookupAccess && poQuery.isPending) || (scope.can('fnd.warehouse.view') && warehouses.isPending) || (poId && options.isPending)].some(Boolean) ? <LoadingState /> : null}
    {[poQuery, warehouses, options].map((q, i) => q.isError && !posted ? <ErrorState key={i} problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : null)}
    {posted ? <Notice tone="info" title={t('purchasing.receiptDocumentPosted')}><p>{posted.receiptNo} · {posted.lines.length} {t('purchasing.poLines')} · {posted.totalAmount} {posted.currencyCode}</p></Notice> : null}
    <fieldset disabled={locked || preview.isPending} className="flex flex-wrap items-end gap-3">
      <Field label={t('ux.receiptPoSearch')}><Input maxLength={80} value={searchDraft} onChange={(e) => setSearchDraft(e.target.value)} /></Field>
      <Button type="button" variant="secondary" onClick={() => setSearch(searchDraft.trim())}>{t('ux.receiptSearch')}</Button>
      <Button type="button" variant="secondary" onClick={() => { change(() => {}); if (poId) void options.refetch(); void poQuery.refetch(); }}>{t('ux.receiptRefresh')}</Button>
      <p className="text-xs text-fg-muted">{t('ux.receiptSearchHint')}</p>
    </fieldset>
    <form onSubmit={submit} className="space-y-4">
      <fieldset disabled={locked || preview.isPending} className="grid gap-4 rounded-surface border border-line bg-surface p-4 sm:grid-cols-2 lg:grid-cols-4">
        <Field label={t('ux.receiptNo')} required><Input required maxLength={64} value={receiptNo} onChange={(e) => change(() => setReceiptNo(e.target.value))} /></Field>
        <Field label={t('ux.poId')} required><select required className={selectClass} value={poId} onChange={(e) => change(() => { setPoId(e.target.value); setSelected({}); })}><option value="">{t('ux.choosePurchaseOrder')}</option>{orders.map((p) => <option key={p.id} value={p.id}>{p.poNo} · {p.lines.length || t('purchasing.poLegacy')} {t('purchasing.poLines')}</option>)}</select></Field>
        <Field label={t('ux.warehouseId')} required><select required className={selectClass} value={warehouseId} onChange={(e) => change(() => setWarehouseId(e.target.value))}><option value="">{t('ux.chooseWarehouse')}</option>{warehouses.data?.items.filter((w) => w.state === 'active').map((w) => <option key={w.id} value={w.id}>{w.code} — {w.name}</option>)}</select></Field>
        <Field label={t('ux.receiptDate')} required><Input required type="date" min={order?.orderDate} value={receiptDate} onChange={(e) => change(() => setReceiptDate(e.target.value))} /></Field>
      </fieldset>
      {order ? <fieldset disabled={locked || preview.isPending} className="space-y-3">
        <legend className="mb-2 font-medium">{order.poNo} · v{order.version} · {payload.length}/{sources.length} {t('purchasing.receiptSelectedLines')}</legend>
        <div className="flex gap-3"><Button type="button" variant="secondary" onClick={chooseRemaining}>{t('purchasing.receiptChooseRemaining')}</Button><Button type="button" variant="secondary" onClick={() => change(() => setSelected({}))}>{t('purchasing.receiptClearSelection')}</Button></div>
        {sources.map((source) => {
          const available = options.data?.sources.find((s) => s.poLineId === source.id);
          const value = selected[source.key];
          const review = hasPreview ? result?.lines.find((l) => l.poLineId === source.id) : null;
          return <section key={source.key} className="space-y-3 rounded-surface border border-line bg-surface p-4">
            <label className="flex items-center gap-3 font-medium"><input type="checkbox" disabled={!available?.uoms.length} checked={Boolean(value)} onChange={(e) => { const checked = e.target.checked; change(() => setSelected((old) => {
              if (!checked) { const next = { ...old }; delete next[source.key]; return next; }
              return { ...old, [source.key]: { uomId: available?.uoms.find((u) => u.uomId === u.baseUomId)?.uomId ?? '', quantity: remaining(source.quantity, source.receivedQty) } };
            })); }} />#{source.lineNo} · {source.itemCode} — {source.itemName}</label>
            <p className="text-sm text-fg-muted">{t('ux.receiptOrdered')}: {source.quantity} · {t('ux.receiptReceived')}: {source.receivedQty} · {t('ux.receiptRemaining')}: {remaining(source.quantity, source.receivedQty) || '0'} {source.uomCode} · {source.date}</p>
            {!available?.uoms.length ? <Notice tone="warning" title={t('purchasing.receiptLineUnavailable')} /> : null}
            {value ? <div className="grid gap-3 sm:grid-cols-2">
              <Field label={t('ux.receiptUom')} required><select required className={selectClass} value={value.uomId} onChange={(e) => { const uomId = e.target.value; change(() => setSelected((old) => ({ ...old, [source.key]: { ...value, uomId } }))); }}><option value="">{t('ux.receiptChooseUom')}</option>{available?.uoms.map((u) => <option key={u.uomId} value={u.uomId}>{u.uomCode} · × {u.conversionFactor} {u.baseUomCode}</option>)}</select></Field>
              <Field label={t('ux.quantity')} required><Input required inputMode="decimal" maxLength={29} aria-invalid={review?.exceedsTolerance} value={value.quantity} onChange={(e) => { const quantity = e.target.value; change(() => setSelected((old) => ({ ...old, [source.key]: { ...value, quantity } }))); }} /></Field>
            </div> : null}
            {review ? <div aria-live="polite" className="space-y-1 text-sm"><p>{review.receivedQuantity} {review.uom.uomCode} × {review.uom.conversionFactor} = {review.baseQuantity} {review.uom.baseUomCode}</p>
              <p>{t('ux.receiptMaximum')}: {review.maximumQuantity} · {t('ux.receiptAfter')}: {review.afterReceiptQuantity} {review.uom.baseUomCode}</p>
              <p>{t('ux.receiptEstimate')}: {review.estimatedAmount} {review.currencyCode}</p>
              <Notice tone={review.exceedsTolerance || review.exceedsOrdered ? 'warning' : 'info'} title={t(review.exceedsTolerance ? 'ux.receiptOverTolerance' : review.exceedsOrdered ? 'ux.receiptAboveOrder' : review.isPartial ? 'ux.receiptPartial' : 'ux.receiptFull')} /></div> : null}
          </section>;
        })}
      </fieldset> : null}
      {staleSelection ? <Notice tone="warning" title={t('purchasing.receiptStaleSelection')} /> : null}
      <ResponsiveTaskBar>
        <p className="text-sm" aria-live="polite">{hasPreview && result ? `${t('purchasing.receiptDocumentTotal')}: ${result.estimatedAmount} ${result.currencyCode}` : t('purchasing.receiptPreviewRequired')}</p>
        <Button type="button" variant="secondary" pending={preview.isPending} disabled={locked || !canPreview} onClick={runPreview}>{t('ux.receiptPreview')}</Button>
        <Button type="submit" formNoValidate={uncertain} pending={mut.isPending} disabled={(!canPost && !uncertain) || Boolean(posted) || preview.isPending}>{t(uncertain ? 'ux.receiptRetry' : 'purchasing.receiptPostDocument')}</Button>
      </ResponsiveTaskBar>
    </form>
  </DocumentFrame>;
}
