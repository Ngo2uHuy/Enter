import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { listInboundInvoices, verifyInboundInvoice } from './apApi';

export function InboundInvoicesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [mst, setMst] = useState('');
  const [series, setSeries] = useState('1C26TAA');
  const [no, setNo] = useState('');
  const [gross, setGross] = useState('5500000');
  const [payMethod, setPayMethod] = useState('bank_transfer');
  const q = useQuery({ queryKey: scope.key('ap', 'inbound'), queryFn: ({ signal }) => listInboundInvoices(base, signal), enabled: scope.can('ap.inbound_invoice.view') });
  const verMut = useMutation({ mutationFn: () => verifyInboundInvoice(base, { sellerTaxId: mst.trim(), invoiceSeries: series.trim(), invoiceNumber: no.trim(), invoiceDate: new Date().toISOString().slice(0, 10), totalGross: gross.trim(), vatAmount: '500000', paymentMethod: payMethod, sellerMstStatus: 'active', ruleVersion: 'ND181-2025', sourcePortal: 'GDT' }, key.get()), retry: false, onSuccess: () => { setOpen(false); setNo(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('ap', 'inbound') }); } });
  if (!scope.can('ap.inbound_invoice.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('subledger.inboundTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('subledger.inboundDesc')}</p></div>
      {scope.can('ap.inbound_invoice.verify') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('subledger.verifyInbound')}</Button> : null}
    </div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.sellerTaxId} · {x.invoiceSeries}/{x.invoiceNumber} ({x.deductibleStatus})</h2>
        <p className="text-xs text-fg-muted">{x.invoiceDate} · gross {x.totalGross} · {x.paymentMethod} · MST {x.sellerMstStatus} · {x.ruleVersion}</p>
      </article>)}</div> : <EmptyState title={t('subledger.empty')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('subledger.verifyInbound')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={verMut.isPending} disabled={!mst.trim() || !no.trim()} onClick={() => verMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label="Seller MST" required><Input value={mst} onChange={(e) => { setMst(e.target.value); key.rotate(); }} /></Field>
        <div className="grid gap-3 sm:grid-cols-2"><Field label="Series" required><Input value={series} onChange={(e) => setSeries(e.target.value)} /></Field><Field label="Number" required><Input value={no} onChange={(e) => { setNo(e.target.value); key.rotate(); }} /></Field></div>
        <div className="grid gap-3 sm:grid-cols-2"><Field label="Gross (VND)" required><Input value={gross} onChange={(e) => setGross(e.target.value)} /></Field>
          <Field label="Payment method" required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={payMethod} onChange={(e) => setPayMethod(e.target.value)}><option value="bank_transfer">bank_transfer</option><option value="cash">cash</option></select></Field></div>
        {verMut.isError ? <IamMutationError error={verMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
