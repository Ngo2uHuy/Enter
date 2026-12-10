import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { createLedger, listLedgers } from './api';

export function LedgersPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [code, setCode] = useState('MAIN');
  const [name, setName] = useState('');
  const [std, setStd] = useState('TT99');
  const [currency, setCurrency] = useState('VND');
  const query = useQuery({ queryKey: scope.key('fin', 'ledgers'), queryFn: ({ signal }) => listLedgers(base, signal), enabled: scope.can('fin.ledger.view') });
  const createMut = useMutation({ mutationFn: () => createLedger(base, { code: code.trim(), name: name.trim(), ledgerType: 'primary', accountingStandard: std, functionalCurrency: currency.trim().toUpperCase() }, key.get()), retry: false, onSuccess: () => { setOpen(false); setName(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'ledgers') }); } });
  if (!scope.can('fin.ledger.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.ledgersTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.ledgersDesc')}</p></div>
      {scope.can('fin.ledger.configure') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('finance.createLedger')}</Button> : null}
    </div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((l) => <article key={l.id} className="p-4">
        <h2 className="font-medium">{l.code} — {l.name} ({l.state})</h2>
        <p className="text-xs text-fg-muted">{l.ledgerType} · {l.accountingStandard} · {l.functionalCurrency}</p>
      </article>)}</div> : <EmptyState title={t('finance.noLedgers')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('finance.createLedger')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={createMut.isPending} disabled={!code.trim() || !name.trim()} onClick={() => createMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('foundation.code')} required><Input value={code} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('foundation.name')} required><Input value={name} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
        <div className="grid gap-3 sm:grid-cols-2"><Field label={t('foundation.regime')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={std} onChange={(e) => setStd(e.target.value)}><option value="TT99">TT99</option><option value="TT133">TT133</option><option value="TT58">TT58</option></select></Field>
          <Field label={t('foundation.currency')} required><Input value={currency} onChange={(e) => { setCurrency(e.target.value); key.rotate(); }} /></Field></div>
        {createMut.isError ? <IamMutationError error={createMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
