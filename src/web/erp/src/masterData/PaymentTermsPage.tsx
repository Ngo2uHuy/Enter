import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError, TenantScopeLabel } from '../identity/IdentityShared';
import { createTerm, listTerms } from './api';

export function PaymentTermsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [days, setDays] = useState('30');
  const query = useQuery({ queryKey: scope.key('mdm', 'terms'), queryFn: ({ signal }) => listTerms(base, signal), enabled: scope.can('mdm.terms.view') });
  const mutation = useMutation({ mutationFn: () => createTerm(base, { code: code.trim(), name: name.trim(), netDays: Number.parseInt(days, 10), cutoffDay: null, holidayPolicy: 'next_business_day' }, key.get()), retry: false, onSuccess: () => { setOpen(false); setCode(''); setName(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('mdm', 'terms') }); } });
  if (!scope.can('mdm.terms.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('masterData.termsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('masterData.termsDesc')}</p></div>
      {scope.can('mdm.terms.configure') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('masterData.createTerm')}</Button> : null}
    </div>
    <TenantScopeLabel />
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((x) => <article key={x.id} className="p-4">
        <h2 className="font-medium">{x.code} — {x.name}</h2><p className="text-xs text-fg-muted">{t('masterData.netDays')}: {x.netDays} · {x.holidayPolicy}</p>
      </article>)}</div> : <EmptyState title={t('masterData.noTerms')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('masterData.createTerm')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!code.trim() || !name.trim()} onClick={() => mutation.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('foundation.code')} required><Input value={code} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('foundation.name')} required><Input value={name} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('masterData.netDays')} required><Input type="number" min={0} max={3650} value={days} onChange={(e) => setDays(e.target.value)} /></Field>
        {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
