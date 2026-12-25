import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, EmptyState, ErrorState, Field, Input, LoadingState, Notice, PermissionDeniedState, ResponsiveTaskBar } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { useDirtyGuard } from '../context/DirtyGuard';
import { IamMutationError } from '../identity/IdentityShared';
import { approveMatchException, listGoodsReceipts, listInvoiceMatches, listPurchaseOrders, matchSupplierInvoice, type InvoiceMatchDto } from './api';
import { getApInvoice } from '../subledger/apApi';

/** UX-03 (/payables/invoices/:invoiceId/matching): đối chiếu 3 cột PO / Receipt / Invoice; không có nút bỏ kiểm tra luật; lệch sẽ hold. */
export function ThreeWayMatchingPage() {
  const { invoiceId } = useParams();
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('pur', 'matches'), queryFn: ({ signal }) => listInvoiceMatches(base, signal), enabled: scope.can('pur.invoice.view') });
  const orders = useQuery({ queryKey: scope.key('pur', 'orders'), queryFn: ({ signal }) => listPurchaseOrders(base, signal), enabled: scope.can('pur.order.view') });
  const receipts = useQuery({ queryKey: scope.key('pur', 'receipts'), queryFn: ({ signal }) => listGoodsReceipts(base, signal), enabled: scope.can('pur.receipt.view') });
  const invoiceQuery = useQuery({ queryKey: scope.key('ap', 'invoice', invoiceId), queryFn: ({ signal }) => getApInvoice(base, invoiceId!, signal), enabled: Boolean(invoiceId) && scope.can('ap.invoice.view') });
  const invoice = invoiceQuery.data;

  const [poId, setPoId] = useState('');
  const [poLineId, setPoLineId] = useState('');
  const [receiptId, setReceiptId] = useState('');
  const [invoiceLineId, setInvoiceLineId] = useState('');
  const [invoiceQty, setInvoiceQty] = useState('');
  const [reason, setReason] = useState('');

  const runMut = useMutation({
    mutationFn: (intent: { body: Record<string, unknown>; key: string }) => matchSupplierInvoice(base, intent.body, intent.key),
    retry: false,
    onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('pur', 'matches') }); },
  });
  const ovMut = useMutation({
    mutationFn: (intent: { match: InvoiceMatchDto; reason: string; key: string }) => approveMatchException(base, intent.match, intent.reason, intent.key),
    retry: false,
    onSuccess: () => { key.rotate(); setReason(''); void client.invalidateQueries({ queryKey: scope.key('pur', 'matches') }); },
  });
  const runUnknown = isUncertainMutationOutcome(runMut.error);
  const overrideUnknown = isUncertainMutationOutcome(ovMut.error);
  const locked = runMut.isPending || ovMut.isPending || runUnknown || overrideUnknown;
  useDirtyGuard(Boolean(poId || receiptId || invoiceQty || reason), locked);
  const change = (update: () => void) => { key.rotate(); runMut.reset(); ovMut.reset(); update(); };

  if (!scope.can('pur.invoice.view')) return <PermissionDeniedState />;
  const matches = q.data?.items.filter((m) => m.supplierInvoiceId === invoiceId) ?? [];
  const latest = matches[0];
  const selectedPo = orders.data?.items.find((p) => p.id === poId && p.supplierPartyId === invoice?.partyId);
  const selectedLine = selectedPo?.lines.find((l) => l.id === poLineId);
  const selectedReceipt = receipts.data?.items.find((r) => r.id === receiptId && r.poId === poId && r.poLineId === (selectedLine?.id ?? null) && r.status === 'posted');
  const selectedInvoiceLine = invoice?.lines.find((l) => l.id === invoiceLineId);
  const effectiveNetAmount = selectedInvoiceLine ? selectedInvoiceLine.netAmount : (invoice?.subtotalAmount ?? '');
  const valid = Boolean(invoice && selectedPo && (selectedPo.lines.length === 0 || selectedLine) && (!receiptId || selectedReceipt) && (invoice.lines.length === 0 || selectedInvoiceLine) && /^\d+(\.\d{1,8})?$/.test(invoiceQty));
  const onSubmit = (e: FormEvent) => {
    e.preventDefault();
    if (runMut.isPending || ovMut.isPending || overrideUnknown) return;
    if (runUnknown && runMut.variables) { runMut.mutate(runMut.variables); return; }
    if (valid) runMut.mutate({ key: key.get(), body: { poId, poLineId: selectedLine?.id ?? null, receiptId: receiptId || null,
      supplierInvoiceId: invoiceId ?? '', invoiceLineId: selectedInvoiceLine?.id ?? null, matchMode: receiptId ? 'three_way' : 'two_way', invoiceQty, invoiceAmount: effectiveNetAmount } });
  };

  return (
    <DocumentFrame title={t('ux.matchTitle')} documentNumber={invoiceId ?? ''} status={latest?.status ?? 'draft'} subtitle={t('ux.matchDesc')}>
      <Notice tone="info" title={t('ux.matchBoundaryTitle')}>{t('ux.matchBoundaryDesc')}</Notice>
      {runMut.error ? <IamMutationError error={runMut.error} /> : null}
      {ovMut.error ? <IamMutationError error={ovMut.error} /> : null}
      {runUnknown || overrideUnknown ? <Notice tone="warning" title={t('ux.receiptUnknown')} /> : null}
      {[orders, receipts, invoiceQuery].map((lookup, index) => lookup.isError ? <ErrorState key={index} problem={isApiError(lookup.error) ? lookup.error.toProblem() : null} onRetry={() => void lookup.refetch()} /> : null)}
      {invoice?.isHeld ? <Notice tone="warning" title={t('ux.invoiceOnHold')}>{invoice.holdReason}</Notice> : null}
      <form onSubmit={onSubmit} className="grid gap-4 rounded-surface border border-line bg-surface p-5 md:grid-cols-3">
        <fieldset disabled={locked} className="contents">
        <div className="space-y-3"><h2 className="font-medium">1. {t('ux.poId')}</h2><Field label={t('ux.poId')} required><select required className="rounded-control border border-line bg-surface p-2" value={poId} onChange={(e) => change(() => { setPoId(e.target.value); setPoLineId(''); setReceiptId(''); })}><option value="">{t('ux.choosePurchaseOrder')}</option>{orders.data?.items.filter((p) => p.supplierPartyId === invoice?.partyId && p.currencyCode === invoice.currencyCode && (p.status === 'approved' || p.status === 'partially_received' || p.status === 'received')).map((p) => <option key={p.id} value={p.id}>{p.poNo}</option>)}</select></Field>
          {selectedPo?.lines.length ? <Field label={t('purchasing.poSourceLine')} required><select required className="rounded-control border border-line bg-surface p-2" value={poLineId} onChange={(e) => change(() => { setPoLineId(e.target.value); setReceiptId(''); })}><option value="">{t('purchasing.poChooseLine')}</option>{selectedPo.lines.map((l) => <option key={l.id} value={l.id}>#{l.lineNo} · {l.itemCode} · {l.quantity} {l.baseUomCode} · {l.unitPrice}</option>)}</select></Field> : null}
          {selectedPo ? <p>{selectedLine?.quantity ?? (selectedPo.lines.length ? '—' : selectedPo.quantity)} × {selectedLine?.unitPrice ?? (selectedPo.lines.length ? '—' : selectedPo.unitPrice)} · {selectedPo.currencyCode} · {selectedPo.status}</p> : null}</div>
        <div className="space-y-3"><h2 className="font-medium">2. {t('ux.goodsReceipt')}</h2><Field label={t('ux.goodsReceipt')}><select className="rounded-control border border-line bg-surface p-2" value={receiptId} onChange={(e) => change(() => setReceiptId(e.target.value))}><option value="">{t('ux.twoWayMatch')}</option>{receipts.data?.items.filter((r) => r.poId === poId && r.poLineId === (selectedLine?.id ?? null) && r.status === 'posted').map((r) => <option key={r.id} value={r.id}>{r.receiptNo} · {r.quantity}</option>)}</select></Field>{selectedReceipt ? <p>{selectedReceipt.receiptDate} · {selectedReceipt.quantity} × {selectedReceipt.unitCost} · {selectedReceipt.status}</p> : null}</div>
        <div className="space-y-3"><h2 className="font-medium">3. {t('ux.supplierInvoice')}</h2>
          {invoice ? <p>{invoice.supplierInvoiceNo} · {invoice.invoiceDate} · {invoice.state} · {invoice.matchStatus}</p> : <p>{t('ux.invoiceLookupRequired')}</p>}
          {invoice?.lines.length ? <Field label={t('ux.invoiceLine')} required><select required className="rounded-control border border-line bg-surface p-2" value={invoiceLineId} onChange={(e) => {
            const line = invoice.lines.find((l) => l.id === e.target.value);
            change(() => {
              setInvoiceLineId(e.target.value);
              if (line) {
                setInvoiceQty(line.quantity);
                if (line.poId) setPoId(line.poId);
                if (line.poLineId) setPoLineId(line.poLineId);
                if (line.receiptId) setReceiptId(line.receiptId);
              }
            });
          }}><option value="">{t('ux.chooseInvoiceLine')}</option>{invoice.lines.map((l) => <option key={l.id} value={l.id}>#{l.lineNo} · {l.description} · {l.quantity} · {l.netAmount}</option>)}</select></Field> : null}
          <Field label={`${t('ux.quantity')} (${selectedLine?.baseUomCode ?? 'base UOM'})`} required><Input required inputMode="decimal" value={invoiceQty} onChange={(e) => change(() => setInvoiceQty(e.target.value))} /></Field>
          <Field label={t('purchasing.matchNetAmount')} required><Input readOnly value={effectiveNetAmount} /></Field>
          {invoice ? <p className="text-sm">{t('purchasing.matchInvoiceTax')}: {invoice.taxAmount} · {t('ux.invoiceAmount')}: {invoice.totalAmount} {invoice.currencyCode}</p> : null}
        </div>
        </fieldset>
        <div className="md:col-span-3"><ResponsiveTaskBar>{scope.can('pur.invoice.match') ? <Button type="submit" formNoValidate={runUnknown} pending={runMut.isPending} disabled={(!valid && !runUnknown) || ovMut.isPending || overrideUnknown}>{t(runUnknown ? 'purchasing.poRetry' : 'ux.runMatch')}</Button> : null}</ResponsiveTaskBar></div>
      </form>
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : matches.length ? <div className="space-y-3">{matches.map((m) => (
          <article key={m.id} className="flex flex-wrap items-center justify-between gap-3 rounded-surface border border-line bg-surface p-4">
            <div><h3 className="font-medium">{m.matchMode} · {m.status}</h3><p className="text-xs text-fg-muted">PO {m.poAmount} · RecQty {m.receiptQty} · InvQty {m.invoiceQty} (Var {m.qtyVariance}) · InvAmt {m.invoiceAmount} (PriceVar {m.priceVariance})</p>{m.exceptionReason ? <p>{m.exceptionReason}</p> : null}</div>
            {m.status === 'held' && scope.can('pur.invoice.approve_exception') ? <div className="flex items-center gap-2"><Input disabled={locked} aria-label={t('purchasing.exceptionReason')} placeholder={t('purchasing.exceptionReason')} value={reason} onChange={(e) => change(() => setReason(e.target.value))} /><Button pending={ovMut.isPending} disabled={(!reason.trim() && !overrideUnknown) || runMut.isPending || runUnknown || (overrideUnknown && ovMut.variables?.match.id !== m.id)} onClick={() => ovMut.mutate(overrideUnknown && ovMut.variables ? ovMut.variables : { match: m, reason, key: key.get() })}>{t(overrideUnknown ? 'purchasing.poRetry' : 'purchasing.overrideAction')}</Button></div> : null}
          </article>
        ))}</div> : <EmptyState title={t('purchasing.empty')} />}
    </DocumentFrame>
  );
}
