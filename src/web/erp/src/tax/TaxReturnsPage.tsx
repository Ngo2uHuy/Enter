import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveTaxReturn, exportTaxReturn, listTaxReturns, markTaxReturnFiled, type TaxReturnDto } from './returnsApi';

export function TaxReturnsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [confNo, setConfNo] = useState('');
  const q = useQuery({ queryKey: scope.key('tax', 'returns'), queryFn: ({ signal }) => listTaxReturns(base, signal), enabled: scope.can('tax.return.view') });
  const done = () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('tax', 'returns') }); };
  const appMut = useMutation({ mutationFn: (r: TaxReturnDto) => approveTaxReturn(base, r, key.get()), retry: false, onSuccess: done });
  const expMut = useMutation({ mutationFn: (r: TaxReturnDto) => exportTaxReturn(base, r, key.get()), retry: false, onSuccess: done });
  const fileMut = useMutation({ mutationFn: (r: TaxReturnDto) => markTaxReturnFiled(base, r, confNo.trim(), key.get()), retry: false, onSuccess: () => { setConfNo(''); done(); } });
  if (!scope.can('tax.return.view')) return <PermissionDeniedState />;
  const err = appMut.error ?? expMut.error ?? fileMut.error;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('tax.returnsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('tax.returnsDesc')}</p></div>
    {scope.can('tax.return.mark_filed') ? <input className="w-full max-w-sm rounded-control border border-line bg-surface px-3 py-2 text-sm" placeholder={t('tax.filingConfirmPlaceholder')} value={confNo} onChange={(e) => setConfNo(e.target.value)} aria-label={t('tax.filingConfirmPlaceholder')} /> : null}
    {err ? <IamMutationError error={err} /> : null}
    {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((r) => <article key={r.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{r.returnKind} · {r.taxPeriodKey} ({r.status})</h2><p className="text-xs text-fg-muted">Schema {r.schemaVersion} · Payable {r.payableAmount}{r.filingConfirmationNo ? ` · CQT ${r.filingConfirmationNo}` : ''}</p></div>
        <div className="flex flex-wrap gap-2">
          {r.status === 'draft' && scope.can('tax.return.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(r)}>{t('finance.approveAction')}</Button> : null}
          {(r.status === 'approved' || r.status === 'exported') && scope.can('tax.return.export') ? <Button variant="secondary" pending={expMut.isPending} onClick={() => expMut.mutate(r)}>{t('tax.exportAction')}</Button> : null}
          {(r.status === 'approved' || r.status === 'exported') && scope.can('tax.return.mark_filed') ? <Button pending={fileMut.isPending} disabled={!confNo.trim()} onClick={() => fileMut.mutate(r)}>{t('tax.markFiledAction')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('tax.empty')} />}
  </section>;
}
