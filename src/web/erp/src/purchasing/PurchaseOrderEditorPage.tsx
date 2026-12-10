import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { companyBasePath, tenantBasePath } from '@erp/api-client';
import { Button, DocumentFrame, ErrorState, Field, Input, LoadingState, Notice, PermissionDeniedState, ResponsiveTaskBar } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { useDirtyGuard } from '../context/DirtyGuard';
import { listItems, listParties } from '../masterData/api';
import { amendPurchaseOrderLines, createPurchaseOrder, getPurchaseOrder, type PurchaseOrderDto, type PurchaseOrderLineInput } from './api';

type Line = PurchaseOrderLineInput & { key: string; referenced: boolean; receivedQty: string };
const blank = (): Line => ({ key: crypto.randomUUID(), itemId: '', quantity: '1', unitPrice: '', deliveryDate: '', referenced: false, receivedQty: '0' });
const selectClass = 'w-full rounded-control border border-line bg-surface p-2';
type Intent = { order: PurchaseOrderDto | null; lines: PurchaseOrderLineInput[]; body: Record<string, unknown>; key: string };

/** PUR-03: stable source lines in explicit base UOM; every amendment returns to approval. */
export function PurchaseOrderEditorPage() {
  const scope = useCompanyScope();
  const { orderId } = useParams();
  const query = useQuery({ queryKey: scope.key('pur', 'order', orderId), queryFn: ({ signal }) => getPurchaseOrder(companyBasePath(scope.tenantId, scope.companyId), orderId!, signal), enabled: Boolean(orderId) && scope.can('pur.order.view'), refetchOnWindowFocus: false });
  if (orderId && !scope.can('pur.order.view')) return <PermissionDeniedState />;
  if (orderId && query.isPending) return <LoadingState />;
  if (orderId && query.error) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  return <OrderEditor key={`${scope.tenantId}/${scope.companyId}/${orderId ?? 'new'}`} initial={orderId ? query.data ?? null : null} />;
}

function rows(order: PurchaseOrderDto): Line[] {
  return order.lines.length ? order.lines.map((l) => ({ ...l, key: l.id }))
    : [{ key: crypto.randomUUID(), itemId: order.itemId, quantity: order.quantity, unitPrice: order.unitPrice, deliveryDate: order.orderDate, referenced: false, receivedQty: order.receivedQty }];
}

function OrderEditor({ initial }: { initial: PurchaseOrderDto | null }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [saved, setSaved] = useState(initial);
  const [poNo, setPoNo] = useState(initial?.poNo ?? '');
  const [supplierPartyId, setSupplier] = useState(initial?.supplierPartyId ?? '');
  const [currencyCode, setCurrency] = useState(initial?.currencyCode ?? 'VND');
  const [orderDate, setDate] = useState(initial?.orderDate ?? '');
  const [tolerancePct, setTolerance] = useState(initial?.tolerancePct ?? '0');
  const [lines, setLines] = useState<Line[]>(() => initial ? rows(initial) : [blank()]);
  const [dirty, setDirty] = useState(initial === null);
  const parties = useQuery({ queryKey: scope.key('mdm', 'parties'), queryFn: ({ signal }) => listParties(tenantBasePath(scope.tenantId), signal), enabled: scope.can('mdm.party.view') });
  const items = useQuery({ queryKey: scope.key('mdm', 'items'), queryFn: ({ signal }) => listItems(tenantBasePath(scope.tenantId), signal), enabled: scope.can('mdm.item.view') });
  const mut = useMutation({ mutationFn: (intent: Intent) => intent.order ? amendPurchaseOrderLines(base, intent.order, intent.lines, intent.key) : createPurchaseOrder(base, intent.body, intent.key), retry: false,
    onSuccess: (order) => { key.rotate(); setSaved(order); setLines(rows(order)); setDirty(false); client.setQueryData(scope.key('pur', 'order', order.id), order); void client.invalidateQueries({ queryKey: scope.key('pur', 'orders') }); void client.invalidateQueries({ queryKey: scope.key('pur', 'receivable') }); } });
  const uncertain = isUncertainMutationOutcome(mut.error);
  const legacyReceived = Boolean(saved && saved.lines.length === 0 && saved.receivedQty !== '0');
  const mayWrite = saved ? scope.can('pur.order.amend') && saved.status !== 'cancelled' && !legacyReceived : scope.can('pur.order.create');
  const locked = mut.isPending || uncertain;
  useDirtyGuard(dirty, locked);
  const change = (update: () => void) => { key.rotate(); mut.reset(); setDirty(true); update(); };
  const patch = (index: number, value: Partial<Line>) => change(() => setLines((all) => all.map((l, i) => i === index ? { ...l, ...value } : l)));
  const invalid = !poNo.trim() || !supplierPartyId || !orderDate || !/^[A-Z]{3}$/.test(currencyCode)
    || lines.some((l) => !l.itemId || !/^\d{1,20}(?:\.\d{1,8})?$/.test(l.quantity) || !/^\d{1,20}(?:\.\d{1,8})?$/.test(l.unitPrice) || (l.deliveryDate || orderDate) < orderDate);
  const save = (event: FormEvent) => {
    event.preventDefault();
    if (mut.isPending) return;
    if (uncertain && mut.variables) { mut.mutate(mut.variables); return; }
    if (!mayWrite || !dirty || invalid) return;
    const payload = lines.map((l) => ({ id: l.id, itemId: l.itemId, quantity: l.quantity, unitPrice: l.unitPrice, deliveryDate: l.deliveryDate || orderDate }));
    mut.mutate({ order: saved, lines: payload, key: key.get(), body: { poNo, supplierPartyId, currencyCode, orderDate, tolerancePct, itemId: payload[0]!.itemId, quantity: payload[0]!.quantity, unitPrice: payload[0]!.unitPrice, lines: payload } });
  };
  if (!initial && !scope.can('pur.order.create')) return <PermissionDeniedState />;
  return <DocumentFrame title={t('purchasing.poEditorTitle')} documentNumber={saved?.poNo ?? poNo} status={saved?.status ?? 'draft'} subtitle={t('purchasing.poEditorDesc')}>
    <Notice tone="info" title={t('purchasing.poBaseUomNotice')} />
    {mut.error ? <IamMutationError error={mut.error} /> : null}
    {uncertain ? <Notice tone="warning" title={t('ux.receiptUnknown')} /> : null}
    {legacyReceived ? <Notice tone="warning" title={t('purchasing.poLegacyReceived')} /> : null}
    {[parties, items].map((q, i) => q.isError ? <ErrorState key={i} problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : null)}
    {!scope.can('mdm.party.view') || !scope.can('mdm.item.view') ? <Notice tone="warning" title={t('purchasing.poLookupPermission')} /> : null}
    {(scope.can('mdm.party.view') && parties.isPending) || (scope.can('mdm.item.view') && items.isPending) ? <LoadingState /> : null}
    <form onSubmit={save} className="space-y-5">
      <fieldset disabled={locked || Boolean(saved) || !mayWrite} className="grid gap-4 rounded-surface border border-line bg-surface p-4 sm:grid-cols-2 lg:grid-cols-3">
        <Field label={t('purchasing.poNumber')} required><Input required maxLength={64} value={poNo} onChange={(e) => change(() => setPoNo(e.target.value))} /></Field>
        <Field label={t('purchasing.poSupplier')} required><select required className={selectClass} value={supplierPartyId} onChange={(e) => change(() => setSupplier(e.target.value))}><option value="">{t('purchasing.poChooseSupplier')}</option>{parties.data?.items.filter((p) => p.isSupplier && p.status === 'active').map((p) => <option key={p.id} value={p.id}>{p.code} — {p.legalName}</option>)}</select></Field>
        <Field label={t('purchasing.poDate')} required><Input required type="date" value={orderDate} onChange={(e) => change(() => setDate(e.target.value))} /></Field>
        <Field label={t('purchasing.poCurrency')} required><Input required maxLength={3} value={currencyCode} onChange={(e) => change(() => setCurrency(e.target.value.toUpperCase()))} /></Field>
        <Field label={t('ux.receiptTolerance')} required><Input required inputMode="decimal" value={tolerancePct} onChange={(e) => change(() => setTolerance(e.target.value))} /></Field>
      </fieldset>
      <fieldset disabled={locked || !mayWrite} className="space-y-4">
        <legend className="mb-3 font-medium">{t('purchasing.poLines')} ({lines.length}/100)</legend>
        {lines.map((line, index) => {
          const item = items.data?.items.find((i) => i.id === line.itemId);
          const historical = saved?.lines.find((l) => l.id === line.id);
          return <fieldset key={line.key} className="grid gap-3 rounded-surface border border-line bg-surface p-4 sm:grid-cols-2 lg:grid-cols-4">
            <legend className="px-2 text-sm">#{index + 1} · {historical?.baseUomCode ?? item?.baseUomCode ?? '—'} · {t('ux.receiptReceived')}: {line.receivedQty}</legend>
            <Field label={t('purchasing.poItem')} required><select required disabled={line.referenced} className={selectClass} value={line.itemId} onChange={(e) => patch(index, { itemId: e.target.value })}><option value="">{t('purchasing.poChooseItem')}</option>{line.referenced && historical ? <option value={historical.itemId}>{historical.itemCode} — {historical.itemName}</option> : items.data?.items.filter((i) => i.status === 'active').map((i) => <option key={i.id} value={i.id}>{i.sku} — {i.name} ({i.baseUomCode})</option>)}</select></Field>
            <Field label={t('ux.quantity')} required><Input required inputMode="decimal" maxLength={29} value={line.quantity} onChange={(e) => patch(index, { quantity: e.target.value })} /></Field>
            <Field label={t('purchasing.poBasePrice')} required><Input required disabled={line.referenced} inputMode="decimal" maxLength={29} value={line.unitPrice} onChange={(e) => patch(index, { unitPrice: e.target.value })} /></Field>
            <Field label={t('purchasing.poDeliveryDate')} required><Input required type="date" min={orderDate} value={line.deliveryDate || orderDate} onChange={(e) => patch(index, { deliveryDate: e.target.value })} /></Field>
            <Button type="button" variant="secondary" disabled={lines.length <= 1 || line.referenced} onClick={() => change(() => setLines((all) => all.filter((_, i) => i !== index)))}>{t('purchasing.poRemoveLine')} #{index + 1}</Button>
          </fieldset>;
        })}
        <Button type="button" variant="secondary" disabled={lines.length >= 100} onClick={() => change(() => setLines((all) => [...all, blank()]))}>{t('purchasing.poAddLine')}</Button>
      </fieldset>
      <ResponsiveTaskBar>
        <p className="text-sm">{saved ? `${t('purchasing.poSavedTotal')}: ${saved.totalAmount} ${saved.currencyCode} · v${saved.version}` : t('purchasing.poServerTotal')}{dirty && saved ? ` · ${t('purchasing.poUnsaved')}` : ''}</p>
        {mayWrite || uncertain ? <Button type="submit" formNoValidate={uncertain} pending={mut.isPending} disabled={(!dirty || invalid || !mayWrite) && !uncertain}>{t(uncertain ? 'purchasing.poRetry' : saved ? 'purchasing.poAmend' : 'purchasing.poCreateSubmit')}</Button> : null}
      </ResponsiveTaskBar>
    </form>
  </DocumentFrame>;
}
