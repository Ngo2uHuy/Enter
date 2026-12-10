import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveCitWorkingPaper, approveFctRecord, listCitWorkingPapers, listFctRecords, listPitCertificates, type CitWorkingPaperDto, type FctRecordDto } from './returnsApi';

export function TaxCitPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('tax', 'cit'), queryFn: ({ signal }) => listCitWorkingPapers(base, signal), enabled: scope.can('tax.cit.view') });
  const appMut = useMutation({ mutationFn: (c: CitWorkingPaperDto) => approveCitWorkingPaper(base, c, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('tax', 'cit') }); } });
  if (!scope.can('tax.cit.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('tax.citTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('tax.citDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((c) => <article key={c.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{c.fiscalYear} · {c.periodKind} ({c.status})</h2><p className="text-xs text-fg-muted">Profit {c.accountingProfit} · Non-deductible {c.nondeductibleExpenses}{c.nondeductibleReasonCode ? ` (${c.nondeductibleReasonCode})` : ''} · Taxable {c.taxableIncome} · CIT {c.citExpense} ({c.citRate})</p></div>
        {c.status === 'draft' && scope.can('tax.cit.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(c)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('tax.empty')} />}
  </section>;
}

export function TaxContractorPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('tax', 'fct'), queryFn: ({ signal }) => listFctRecords(base, signal), enabled: scope.can('tax.contractor.view') });
  const appMut = useMutation({ mutationFn: (f: FctRecordDto) => approveFctRecord(base, f, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('tax', 'fct') }); } });
  if (!scope.can('tax.contractor.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('tax.fctTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('tax.fctDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((f) => <article key={f.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{f.contractorName} · {f.contractMode.toUpperCase()} ({f.status})</h2><p className="text-xs text-fg-muted">Amount {f.contractAmount} {f.currencyCode} · FCT VAT {f.fctVatAmount} ({f.vatRate}) · FCT CIT {f.fctCitAmount} ({f.citRate})</p></div>
        {f.status === 'calculated' && scope.can('tax.contractor.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(f)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('tax.empty')} />}
  </section>;
}

export function TaxPitCertificatesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const q = useQuery({ queryKey: scope.key('tax', 'pit-certificates'), queryFn: ({ signal }) => listPitCertificates(base, signal), enabled: scope.can('tax.pit_cert.view') });
  if (!scope.can('tax.pit_cert.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('tax.pitTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('tax.pitDesc')}</p></div>
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((p) => <article key={p.id} className="p-4">
        <h2 className="font-medium">{p.certificateNo} · {p.recipientName} ({p.status})</h2>
        <p className="text-xs text-fg-muted">Tax ID {p.recipientTaxId} · {p.taxPeriodKey} · Taxable {p.taxableIncome} · PIT {p.pitWithheld} · {p.policyVersion}</p>
      </article>)}</div> : <EmptyState title={t('tax.empty')} />}
  </section>;
}
