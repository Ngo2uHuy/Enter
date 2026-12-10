import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { listLedgers } from './api';
import { approveRecurring, createRecurring, listRecurring, type RecurringDto } from './extendedApi';

export function RecurringPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [code, setCode] = useState('ACC-RENT');
  const [name, setName] = useState('');
  const ledgers = useQuery({ queryKey: scope.key('fin', 'ledgers'), queryFn: ({ signal }) => listLedgers(base, signal), enabled: scope.can('fin.ledger.view') });
  const query = useQuery({ queryKey: scope.key('fin', 'recurring'), queryFn: ({ signal }) => listRecurring(base, signal), enabled: scope.can('fin.recurring.view') });
  const createMut = useMutation({ mutationFn: () => createRecurring(base, { code: code.trim(), name: name.trim(), ledgerId: ledgers.data?.items[0]?.id, frequency: 'monthly', autoReverseNextPeriod: true, nextRunDate: new Date().toISOString().slice(0, 10), linesJson: '[]', policyVersion: 'rec-v1' }, key.get()), retry: false, onSuccess: () => { setOpen(false); setName(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'recurring') }); } });
  const appMut = useMutation({ mutationFn: (r: RecurringDto) => approveRecurring(base, r, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'recurring') }); } });
  if (!scope.can('fin.recurring.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.recurringTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.recurringDesc')}</p></div>
      {scope.can('fin.recurring.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('finance.createRecurring')}</Button> : null}
    </div>
    {appMut.isError ? <IamMutationError error={appMut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((r) => <article key={r.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{r.code} — {r.name} ({r.status})</h2><p className="text-xs text-fg-muted">{r.frequency} · next {r.nextRunDate}{r.autoReverseNextPeriod ? ' · auto-reverse' : ''}</p></div>
        {r.status === 'draft' && scope.can('fin.recurring.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(r)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('finance.noRecurring')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('finance.createRecurring')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={createMut.isPending} disabled={!code.trim() || !name.trim()} onClick={() => createMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('foundation.code')} required><Input value={code} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('foundation.name')} required><Input value={name} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
        {createMut.isError ? <IamMutationError error={createMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
