import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { createDelegation, listDelegations, revokeDelegation, type ApprovalDelegationDto } from './api';

export function DelegationsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [delegateId, setDelegateId] = useState('');
  const [docTypes, setDocTypes] = useState('journal,purchase_order');
  const [maxAmount, setMaxAmount] = useState('50000000');
  const [days, setDays] = useState('7');
  const [reason, setReason] = useState('');
  const query = useQuery({ queryKey: scope.key('wfl', 'delegations'), queryFn: ({ signal }) => listDelegations(base, signal), enabled: scope.can('wfl.delegation.view') });
  const createMut = useMutation({ mutationFn: () => createDelegation(base, { delegateUserId: delegateId.trim(), documentTypes: docTypes.split(',').map((x) => x.trim()).filter(Boolean), maxAmount: maxAmount.trim(), currencyCode: 'VND', startsAt: null, durationDays: Number.parseInt(days, 10) || 7, reason: reason.trim() }, key.get()), retry: false, onSuccess: () => { setOpen(false); setDelegateId(''); setReason(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('wfl', 'delegations') }); } });
  const revMut = useMutation({ mutationFn: (d: ApprovalDelegationDto) => revokeDelegation(base, d, 'Revoked via UI', key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('wfl', 'delegations') }); } });
  if (!scope.can('wfl.delegation.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('workflow.delegationsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('workflow.delegationsDesc')}</p></div>
      {scope.can('wfl.delegation.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('workflow.createDelegation')}</Button> : null}
    </div>
    {revMut.isError ? <IamMutationError error={revMut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((d) => <article key={d.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium font-mono text-sm">{d.delegateUserId} ({d.status})</h2>
          <p className="text-xs text-fg-muted">{d.documentTypes.join(', ')} · max {d.maxAmount} {d.currencyCode} · {d.startsAt.slice(0, 10)} → {d.endsAt.slice(0, 10)}</p></div>
        {d.status === 'active' && scope.can('wfl.delegation.revoke') ? <Button pending={revMut.isPending} onClick={() => revMut.mutate(d)}>{t('workflow.revokeDelegation')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('workflow.noDelegations')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('workflow.createDelegation')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={createMut.isPending} disabled={!delegateId.trim() || !reason.trim()} onClick={() => createMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('workflow.delegateUserId')} required><Input value={delegateId} onChange={(e) => { setDelegateId(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('workflow.documentTypes')} required><Input value={docTypes} onChange={(e) => { setDocTypes(e.target.value); key.rotate(); }} /></Field>
        <div className="grid gap-3 sm:grid-cols-2"><Field label={t('workflow.maxAmount')} required><Input value={maxAmount} onChange={(e) => { setMaxAmount(e.target.value); key.rotate(); }} /></Field>
          <Field label={t('workflow.durationDays')} required><Input value={days} onChange={(e) => { setDays(e.target.value); key.rotate(); }} /></Field></div>
        <Field label={t('iam.reason')} required><Input value={reason} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
        {createMut.isError ? <IamMutationError error={createMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
