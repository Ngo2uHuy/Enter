import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveEinvoiceSeries, listEinvoices, listEinvoiceSeries, type EinvoiceSeriesDto } from './einvoiceApi';

export function TaxEinvoiceLifecyclePage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('tax', 'einvoice-series'), queryFn: ({ signal }) => listEinvoiceSeries(base, signal), enabled: scope.can('tax.einvoice_lifecycle.view') });
  const appMut = useMutation({ mutationFn: (s: EinvoiceSeriesDto) => approveEinvoiceSeries(base, s, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('tax', 'einvoice-series') }); } });
  if (!scope.can('tax.einvoice_lifecycle.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('tax.lifecycleTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('tax.lifecycleDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((s) => <article key={s.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{s.formCode}/{s.seriesCode} · {s.providerCode} ({s.status})</h2><p className="text-xs text-fg-muted">XML {s.xmlSchemaVersion} · {s.numberingOwner} · {s.isPosCashRegister ? 'POS' : 'Standard'} · {s.effectiveFrom}</p></div>
        {s.status === 'draft' && scope.can('tax.einvoice_lifecycle.register') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(s)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('tax.empty')} />}
  </section>;
}

export function TaxEinvoicesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('tax', 'einvoices'), queryFn: ({ signal }) => listEinvoices(base, signal), enabled: scope.can('tax.einvoice.view') });
  if (!scope.can('tax.einvoice.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('tax.einvoicesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('tax.einvoicesDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((d) => <article key={d.id} className="p-4">
        <h2 className="font-medium">{d.internalRequestRef} · {d.providerInvoiceNo ?? '—'} ({d.status})</h2>
        <p className="text-xs text-fg-muted">{d.totalAmount} (VAT {d.vatAmount}) · {d.paymentMethod} · CQT {d.taxAuthorityCode ?? '—'} · {d.lockedCorrectionMethod ? `Lock: ${d.lockedCorrectionMethod}` : d.xmlSchemaVersion}</p>
      </article>)}</div> : <EmptyState title={t('tax.empty')} />}
  </section>;
}
