import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveTaxCode, createTaxCode, listTaxCodes, type TaxCodeDto } from './api';

export function TaxCodesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [code, setCode] = useState('VAT8');
  const [name, setName] = useState('');
  const [taxKind, setTaxKind] = useState('vat_output');
  const [rate, setRate] = useState('0.08');
  const [basis, setBasis] = useState('NQ204/2025');
  const query = useQuery({ queryKey: scope.key('tax', 'codes'), queryFn: ({ signal }) => listTaxCodes(base, signal), enabled: scope.can('tax.code.view') });
  const createMut = useMutation({ mutationFn: () => createTaxCode(base, { countryCode: 'VN', code: code.trim(), name: name.trim(), taxKind, rate: rate.trim(), priceMode: 'exclusive', roundingMode: 'per_line', recoverable: true, accountRole: taxKind === 'vat_input' ? 'input_vat_recoverable' : 'output_vat_payable', effectiveFrom: '2026-01-01', effectiveTo: '2026-12-31', legalBasis: basis.trim() }, key.get()), retry: false, onSuccess: () => { setOpen(false); setName(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('tax', 'codes') }); } });
  const appMut = useMutation({ mutationFn: (tc: TaxCodeDto) => approveTaxCode(base, tc, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('tax', 'codes') }); } });
  if (!scope.can('tax.code.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('tax.codesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('tax.codesDesc')}</p></div>
      {scope.can('tax.code.configure') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('tax.createCode')}</Button> : null}
    </div>
    {appMut.isError ? <IamMutationError error={appMut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((tc) => <article key={tc.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{tc.code} — {tc.name} ({tc.status})</h2>
          <p className="text-xs text-fg-muted">{tc.taxKind} · rate {tc.rate} · {tc.priceMode}/{tc.roundingMode} · {tc.effectiveFrom} → {tc.effectiveTo ?? '∞'} · {tc.legalBasis}</p></div>
        {tc.status === 'draft' && scope.can('tax.code.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(tc)}>{t('tax.approveCode')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('tax.noCodes')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('tax.createCode')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={createMut.isPending} disabled={!code.trim() || !name.trim() || !basis.trim()} onClick={() => createMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('foundation.code')} required><Input value={code} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('foundation.name')} required><Input value={name} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
        <div className="grid gap-3 sm:grid-cols-2"><Field label={t('tax.taxKind')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={taxKind} onChange={(e) => setTaxKind(e.target.value)}><option value="vat_output">vat_output</option><option value="vat_input">vat_input</option><option value="vat_zero">vat_zero</option><option value="vat_exempt">vat_exempt</option><option value="wht">wht</option><option value="fct">fct</option></select></Field>
          <Field label={t('tax.rate')} required><Input value={rate} onChange={(e) => { setRate(e.target.value); key.rotate(); }} /></Field></div>
        <Field label={t('tax.legalBasis')} required><Input value={basis} onChange={(e) => { setBasis(e.target.value); key.rotate(); }} /></Field>
        {createMut.isError ? <IamMutationError error={createMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
