import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { createCoaAccount, listCoaAccounts } from './api';

export function CoaPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [accType, setAccType] = useState('asset');
  const [side, setSide] = useState('debit');
  const query = useQuery({ queryKey: scope.key('mdm', 'coa'), queryFn: ({ signal }) => listCoaAccounts(base, signal), enabled: scope.can('mdm.coa.view') });
  const mutation = useMutation({ mutationFn: () => createCoaAccount(base, { code: code.trim(), name: name.trim(), accountType: accType, normalSide: side, postable: true, status: 'active', effectiveFrom: new Date().toISOString().slice(0, 10), effectiveTo: null, parentId: null }, key.get()), retry: false, onSuccess: () => { setOpen(false); setCode(''); setName(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('mdm', 'coa') }); } });
  if (!scope.can('mdm.coa.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('masterData.coaTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('masterData.coaDesc')}</p></div>
      {scope.can('mdm.coa.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('masterData.createAccount')}</Button> : null}
    </div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((a) => <article key={a.id} className="p-4">
        <h2 className="font-medium">{a.code} — {a.name} ({a.status})</h2><p className="text-xs text-fg-muted">{a.accountType} · {a.normalSide}{a.usedInJournals ? ' · used' : ''}</p>
      </article>)}</div> : <EmptyState title={t('masterData.noAccounts')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('masterData.createAccount')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!code.trim() || !name.trim()} onClick={() => mutation.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('foundation.code')} required><Input value={code} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('foundation.name')} required><Input value={name} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label={t('masterData.accountType')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={accType} onChange={(e) => setAccType(e.target.value)}><option value="asset">asset</option><option value="liability">liability</option><option value="equity">equity</option><option value="revenue">revenue</option><option value="expense">expense</option></select></Field>
          <Field label={t('masterData.normalSide')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={side} onChange={(e) => setSide(e.target.value)}><option value="debit">debit</option><option value="credit">credit</option></select></Field>
        </div>
        {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
