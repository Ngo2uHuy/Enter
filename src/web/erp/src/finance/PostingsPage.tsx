import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveMapping, createMapping, listMappings, type PostingMappingDto } from './extendedApi';

export function PostingsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [eventType, setEventType] = useState('ar.invoice.post');
  const [regime, setRegime] = useState('TT99');
  const [dr, setDr] = useState('trade_receivable');
  const [cr, setCr] = useState('revenue');
  const [desc, setDesc] = useState('');
  const query = useQuery({ queryKey: scope.key('fin', 'mappings'), queryFn: ({ signal }) => listMappings(base, signal), enabled: scope.can('fin.posting.view') });
  const createMut = useMutation({ mutationFn: () => createMapping(base, { eventType: eventType.trim(), regimeId: regime, debitRole: dr.trim(), creditRole: cr.trim(), taxRole: null, description: desc.trim() }, key.get()), retry: false, onSuccess: () => { setOpen(false); setDesc(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'mappings') }); } });
  const appMut = useMutation({ mutationFn: (m: PostingMappingDto) => approveMapping(base, m, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'mappings') }); } });
  if (!scope.can('fin.posting.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.postingsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.postingsDesc')}</p></div>
      {scope.can('fin.posting.mapping.configure') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('finance.createMapping')}</Button> : null}
    </div>
    {appMut.isError ? <IamMutationError error={appMut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((m) => <article key={m.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{m.eventType} ({m.regimeId} · {m.status})</h2><p className="text-xs text-fg-muted">Dr {m.debitRole} / Cr {m.creditRole} · {m.description}</p></div>
        {m.status === 'draft' && scope.can('fin.posting.mapping.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(m)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('finance.noMappings')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('finance.createMapping')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={createMut.isPending} disabled={!desc.trim()} onClick={() => createMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label="Event" required><Input value={eventType} onChange={(e) => { setEventType(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('foundation.regime')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={regime} onChange={(e) => setRegime(e.target.value)}><option value="TT99">TT99</option><option value="TT133">TT133</option><option value="TT58">TT58</option></select></Field>
        <div className="grid gap-3 sm:grid-cols-2"><Field label="Debit role" required><Input value={dr} onChange={(e) => setDr(e.target.value)} /></Field><Field label="Credit role" required><Input value={cr} onChange={(e) => setCr(e.target.value)} /></Field></div>
        <Field label={t('iam.reason')} required><Input value={desc} onChange={(e) => { setDesc(e.target.value); key.rotate(); }} /></Field>
        {createMut.isError ? <IamMutationError error={createMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
