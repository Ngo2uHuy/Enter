import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveEinvoiceCorrection, listEinvoiceCorrections, type EinvoiceCorrectionDto } from './einvoiceApi';

export function TaxEinvoiceAdjustmentsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const canView = scope.can('tax.einvoice.adjust') || scope.can('tax.einvoice.view');
  const q = useQuery({ queryKey: scope.key('tax', 'einvoice-corrections'), queryFn: ({ signal }) => listEinvoiceCorrections(base, signal), enabled: canView });
  const appMut = useMutation({ mutationFn: (c: EinvoiceCorrectionDto) => approveEinvoiceCorrection(base, c, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('tax', 'einvoice-corrections') }); } });
  if (!canView) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('tax.adjustmentsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('tax.adjustmentsDesc')}</p></div>
    {appMut.error ? <IamMutationError error={appMut.error} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((c) => <article key={c.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{c.correctionMethod} · Δ {c.deltaAmount} ({c.status})</h2><p className="text-xs text-fg-muted">{c.reason}{c.notice04ssRef ? ` · 04/SS: ${c.notice04ssRef}` : ''}</p></div>
        {c.status === 'draft' && scope.can('tax.einvoice.notify_error') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(c)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('tax.empty')} />}
  </section>;
}
