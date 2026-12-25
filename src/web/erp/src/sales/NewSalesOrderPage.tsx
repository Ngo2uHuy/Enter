import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { companyBasePath, tenantBasePath } from '@erp/api-client';
import { Button, DocumentFrame, ErrorState, Field, Input, LoadingState, Notice, PermissionDeniedState, ResponsiveTaskBar, formatDecimal } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { useDirtyGuard } from '../context/DirtyGuard';
import { IamMutationError } from '../identity/IdentityShared';
import { listItems, listParties, listUoms } from '../masterData/api';
import { createSalesOrder, editSalesOrderLines, getSalesOrder, listPriceLists, submitSalesOrder, type SalesOrderDto } from './api';

type Line = { key: string; id?: string; itemId: string; uomId: string; priceListId: string; quantity: string; unitPrice: string; discountPct: string; taxRate: string; deliveryDate: string };
const blankLine = (): Line => ({ key: crypto.randomUUID(), itemId: '', uomId: '', priceListId: '', quantity: '1', unitPrice: '', discountPct: '0', taxRate: '0', deliveryDate: '' });
const selectClass = 'w-full rounded-control border border-line bg-surface p-2';
function units(value: string, scale: number): bigint | null {
  if (!new RegExp(`^\\d{1,20}(?:\\.\\d{1,${scale}})?$`).test(value)) return null;
  const [whole = '0', fraction = ''] = value.split('.');
  return BigInt(whole) * 10n ** BigInt(scale) + BigInt(fraction.padEnd(scale, '0'));
}
function estimate(line: Line): bigint | null {
  const qty = units(line.quantity, 8), price = units(line.unitPrice, 8), disc = units(line.discountPct, 6), tax = units(line.taxRate, 6);
  return qty === null || price === null || disc === null || tax === null || qty <= 0n || disc > 1000000n || tax > 1000000n ? null
    : qty * price * (1000000n - disc) * (1000000n + tax);
}
function estimateText(value: bigint): string {
  const base = 10n ** 28n;
  const fraction = (value % base).toString().padStart(28, '0').replace(/0+$/, '');
  return `${value / base}${fraction ? `.${fraction}` : ''}`;
}
type Intent = { kind: 'create' | 'edit' | 'submit'; body: Record<string, unknown>; lines: Record<string, unknown>[]; order: SalesOrderDto | null; key: string };

/** UX-01/SAL-02: line identity, server policy validation, draft and independent submission. */
export function NewSalesOrderPage() {
  const scope = useCompanyScope();
  const [params, setParams] = useSearchParams();
  const id = params.get('orderId');
  const query = useQuery({ queryKey: scope.key('sal', 'order', id), queryFn: ({ signal }) => getSalesOrder(companyBasePath(scope.tenantId, scope.companyId), id!, signal), enabled: Boolean(id) && scope.can('sal.order.view'), refetchOnWindowFocus: false });
  if (id && !scope.can('sal.order.view')) return <PermissionDeniedState />;
  if (id && query.isPending) return <LoadingState />;
  if (id && query.error) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  return <SalesOrderEditor key={`${scope.tenantId}/${scope.companyId}/${id ?? 'new'}`} initialOrder={id ? query.data ?? null : null} onCreated={(orderId) => setParams({ orderId }, { replace: true })} />;
}

function fromSaved(order: SalesOrderDto): Line[] {
  return order.lines.map((l) => ({ key: l.id, id: l.id, itemId: l.itemId, uomId: l.uomId, priceListId: l.priceListId ?? '', quantity: l.quantity, unitPrice: l.unitPrice, discountPct: l.discountPct, taxRate: l.taxRate, deliveryDate: l.deliveryDate }));
}
function SalesOrderEditor({ initialOrder, onCreated }: { initialOrder: SalesOrderDto | null; onCreated: (id: string) => void }) {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const tenant = tenantBasePath(scope.tenantId);
  const key = useIdempotencyKey();
  const [orderNo, setOrderNo] = useState(initialOrder?.orderNo ?? '');
  const [customerPartyId, setCustomerPartyId] = useState(initialOrder?.customerPartyId ?? '');
  const [currencyCode, setCurrencyCode] = useState(initialOrder?.currencyCode ?? 'VND');
  const [orderDate, setOrderDate] = useState(initialOrder?.orderDate ?? '');
  const [lines, setLines] = useState<Line[]>(() => initialOrder ? fromSaved(initialOrder) : [blankLine()]);
  const [saved, setSaved] = useState<SalesOrderDto | null>(initialOrder);
  const [dirty, setDirty] = useState(initialOrder === null);
  const parties = useQuery({ queryKey: scope.key('mdm', 'parties'), queryFn: ({ signal }) => listParties(tenant, signal), enabled: scope.can('mdm.party.view') });
  const items = useQuery({ queryKey: scope.key('mdm', 'items'), queryFn: ({ signal }) => listItems(tenant, signal), enabled: scope.can('mdm.item.view') });
  const uoms = useQuery({ queryKey: scope.key('mdm', 'uoms'), queryFn: ({ signal }) => listUoms(tenant, signal), enabled: scope.can('mdm.uom.view') });
  const prices = useQuery({ queryKey: scope.key('sal', 'priceLists'), queryFn: ({ signal }) => listPriceLists(base, signal), enabled: scope.can('sal.price_list.view') });
  const mut = useMutation({
    mutationFn: (intent: Intent) => intent.kind === 'create' ? createSalesOrder(base, intent.body, intent.key)
      : intent.kind === 'edit' && intent.order ? editSalesOrderLines(base, intent.order.id, intent.order.version, intent.lines, intent.key)
      : submitSalesOrder(base, intent.order!, intent.key),
    retry: false,
    onSuccess: (res) => {
      key.rotate(); setSaved(res); setDirty(false);
      setLines(fromSaved(res));
      client.setQueryData(scope.key('sal', 'order', res.id), res);
      if (!saved) onCreated(res.id);
      void client.invalidateQueries({ queryKey: scope.key('sal', 'orders') });
    },
  });
  const uncertain = isUncertainMutationOutcome(mut.error);
  const locked = mut.isPending || uncertain || (saved !== null && saved.status !== 'draft');
  useDirtyGuard(dirty && (saved !== null || Boolean(orderNo || customerPartyId || lines.some((l) => l.itemId || l.unitPrice))), mut.isPending || uncertain);
  if (!initialOrder && !scope.can('sal.order.create')) return <PermissionDeniedState />;
  const change = () => { key.rotate(); mut.reset(); setDirty(true); };
  const update = (index: number, patch: Partial<Line>) => { change(); setLines((old) => old.map((line, i) => i === index ? { ...line, ...patch } : line)); };
  const estimates = lines.map(estimate);
  const total = estimates.every((x) => x !== null) ? estimates.reduce((sum, x) => sum + (x ?? 0n), 0n) : null;
  const invalid = lines.some((l, i) => !l.itemId || !l.uomId || !l.priceListId || !l.deliveryDate || l.deliveryDate < orderDate || estimates[i] === null);
  const missingAccess = !['mdm.party.view', 'mdm.item.view', 'mdm.uom.view', 'sal.price_list.view'].every(scope.can);
  const save = (event: FormEvent) => {
    event.preventDefault();
    if (locked || invalid) return;
    const payload = lines.map((l) => ({ id: l.id, itemId: l.itemId, uomId: l.uomId, priceListId: l.priceListId || null, quantity: l.quantity, unitPrice: l.unitPrice, discountPct: l.discountPct, taxRate: l.taxRate, deliveryDate: l.deliveryDate }));
    mut.mutate({ kind: saved ? 'edit' : 'create', order: saved, lines: payload, key: key.get(), body: { orderNo, customerPartyId, currencyCode, orderDate, isConsignment: false, lines: payload, submit: false } });
  };
  return <DocumentFrame title={t('ux.soNewTitle')} documentNumber={saved?.orderNo ?? orderNo} status={saved?.status ?? 'draft'} subtitle={t('ux.soLinesDesc')}>
    {mut.error ? <IamMutationError error={mut.error} /> : null}
    {uncertain ? <Notice tone="warning" title={t('ux.soUnknown')}><Button type="button" onClick={() => mut.variables && mut.mutate(mut.variables)} pending={mut.isPending}>{t('ux.soRetry')}</Button></Notice> : null}
    {missingAccess ? <Notice tone="warning" title={t('ux.soLookupPermissions')} /> : null}
    {[parties, items, uoms, prices].map((query, index) => query.error ? <ErrorState key={index} problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} /> : null)}
    <form onSubmit={save} className="space-y-4">
      <fieldset disabled={locked || saved !== null} className="grid gap-4 rounded-surface border border-line bg-surface p-5 sm:grid-cols-2 lg:grid-cols-4">
        <Field label={t('ux.orderNo')} required><Input required maxLength={64} value={orderNo} onChange={(e) => { change(); setOrderNo(e.target.value); }} /></Field>
        <Field label={t('ux.customerId')} required><select required className={selectClass} value={customerPartyId} onChange={(e) => { change(); setCustomerPartyId(e.target.value); }}><option value="">{t('ux.soChooseCustomer')}</option>{parties.data?.items.filter((p) => p.isCustomer && p.status === 'active').map((p) => <option key={p.id} value={p.id}>{p.code} — {p.legalName}</option>)}</select></Field>
        <Field label={t('ux.currency')} required><Input required maxLength={3} value={currencyCode} onChange={(e) => { change(); setCurrencyCode(e.target.value.toUpperCase()); }} /></Field>
        <Field label={t('ux.orderDate')} required><Input required type="date" value={orderDate} onChange={(e) => { change(); setOrderDate(e.target.value); }} /></Field>
      </fieldset>
      <fieldset disabled={locked || (saved !== null && !scope.can('sal.order.edit'))} className="space-y-3">
        <div className="overflow-x-auto rounded-surface border border-line bg-surface">
          <table className="w-full min-w-[1200px] text-sm"><caption className="p-3 text-left font-medium">{t('ux.soLines')} ({lines.length}/100)</caption>
            <thead><tr>{['ux.itemId', 'ux.soUom', 'ux.soPriceList', 'ux.quantity', 'ux.unitPrice', 'ux.discountPct', 'ux.taxRate', 'ux.soDeliveryDate', 'ux.soEstimate', 'ux.soActions'].map((label) => <th key={label} scope="col" className="p-2 text-left">{t(label)}</th>)}</tr></thead>
            <tbody>{lines.map((line, index) => {
              const matchingPrices = prices.data?.items.filter((p) => p.itemId === line.itemId && p.currencyCode === currencyCode && p.status === 'active' && p.effectiveFrom <= orderDate && (!p.effectiveTo || p.effectiveTo >= orderDate)) ?? [];
              const selectedPrice = matchingPrices.find((p) => p.id === line.priceListId);
              const discount = units(line.discountPct, 6), limit = selectedPrice ? units(selectedPrice.maxDiscountPct, 6) : null;
              const exceeds = discount !== null && limit !== null && discount > limit;
              return <tr key={line.key} className="border-t border-line align-top">
                <td className="p-2"><select required aria-label={`${index + 1} ${t('ux.itemId')}`} className={selectClass} value={line.itemId} onChange={(e) => { const item = items.data?.items.find((x) => x.id === e.target.value); update(index, { itemId: e.target.value, uomId: item?.baseUomId ?? '', priceListId: '', unitPrice: '', deliveryDate: line.deliveryDate || orderDate }); }}><option value="">{t('ux.soChooseItem')}</option>{items.data?.items.filter((i) => i.status === 'active').map((i) => <option key={i.id} value={i.id}>{i.sku} — {i.name}</option>)}</select></td>
                <td className="p-2"><select required aria-label={`${index + 1} ${t('ux.soUom')}`} className={selectClass} value={line.uomId} onChange={(e) => update(index, { uomId: e.target.value })}><option value="">—</option>{uoms.data?.items.filter((u) => u.status === 'active').map((u) => <option key={u.id} value={u.id}>{u.code}</option>)}</select></td>
                <td className="p-2"><select required aria-label={`${index + 1} ${t('ux.soPriceList')}`} className={selectClass} value={line.priceListId} onChange={(e) => { const p = matchingPrices.find((x) => x.id === e.target.value); update(index, { priceListId: e.target.value, unitPrice: p?.unitPrice ?? '' }); }}><option value="">—</option>{matchingPrices.map((p) => <option key={p.id} value={p.id}>{p.code} · {p.unitPrice}</option>)}</select></td>
                <td className="p-2"><Input required aria-label={`${index + 1} ${t('ux.quantity')}`} inputMode="decimal" value={line.quantity} onChange={(e) => update(index, { quantity: e.target.value })} /></td>
                <td className="p-2"><Input required aria-label={`${index + 1} ${t('ux.unitPrice')}`} inputMode="decimal" value={line.unitPrice} onChange={(e) => update(index, { unitPrice: e.target.value })} /></td>
                <td className="p-2"><Input required aria-label={`${index + 1} ${t('ux.discountPct')}`} aria-invalid={exceeds} inputMode="decimal" value={line.discountPct} onChange={(e) => update(index, { discountPct: e.target.value })} />{selectedPrice ? <small>{t('ux.maxDiscountPct')}: {selectedPrice.maxDiscountPct}</small> : null}{exceeds ? <p className="text-danger">{t('ux.soDiscountWarning')}</p> : null}</td>
                <td className="p-2"><Input required aria-label={`${index + 1} ${t('ux.taxRate')}`} inputMode="decimal" value={line.taxRate} onChange={(e) => update(index, { taxRate: e.target.value })} /></td>
                <td className="p-2"><Input required aria-label={`${index + 1} ${t('ux.soDeliveryDate')}`} type="date" min={orderDate} value={line.deliveryDate} onChange={(e) => update(index, { deliveryDate: e.target.value })} /></td>
                <td className="p-2 tabular-nums">{estimates[index] !== null ? estimateText(estimates[index]!) : '—'}</td>
                <td className="p-2"><Button type="button" disabled={lines.length === 1} onClick={() => { change(); setLines((old) => old.filter((_, i) => i !== index)); }}>{t('ux.soRemove')}</Button></td>
              </tr>;
            })}</tbody>
          </table>
        </div>
        <Button type="button" disabled={lines.length >= 100} onClick={() => { change(); setLines((old) => [...old, { ...blankLine(), deliveryDate: orderDate }]); }}>{t('ux.soAddLine')}</Button>
      </fieldset>
      <div className="rounded-surface border border-line bg-surface p-4" aria-live="polite">
        <p>{t('ux.soEstimate')}: {total === null ? '—' : formatDecimal(estimateText(total), { locale: i18n.language })} {currencyCode}</p>
        <p className="text-sm text-muted">{t('ux.soRoundingHint')}</p>
        {saved && !dirty ? <p className="mt-2 font-medium">{t('ux.soServerTotal')}: {formatDecimal(saved.totalAmount, { locale: i18n.language })} {saved.currencyCode} · rev. {saved.revisionNo}</p> : null}
      </div>
      <ResponsiveTaskBar>
        <Button type="submit" pending={mut.isPending} disabled={locked || invalid || missingAccess || !dirty || (saved !== null && !scope.can('sal.order.edit'))}>{t('ux.soSaveDraft')}</Button>
        <Button type="button" disabled={locked || !saved || dirty || !scope.can('sal.order.submit')} onClick={() => saved && mut.mutate({ kind: 'submit', body: {}, lines: [], order: saved, key: key.get() })}>{t('ux.soSendApproval')}</Button>
      </ResponsiveTaskBar>
    </form>
  </DocumentFrame>;
}
