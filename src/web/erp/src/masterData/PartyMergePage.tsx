import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, Field, Input, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { IamMutationError, TenantScopeLabel } from '../identity/IdentityShared';
import { listParties, mergeParties } from './api';

export function PartyMergePage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const key = useIdempotencyKey();
  const [sourceId, setSourceId] = useState('');
  const [targetId, setTargetId] = useState('');
  const [reason, setReason] = useState('');
  const query = useQuery({ queryKey: scope.key('mdm', 'parties'), queryFn: ({ signal }) => listParties(base, signal), enabled: scope.can('mdm.party.merge') });
  const src = query.data?.items.find((p) => p.id === sourceId);
  const mutation = useMutation({
    mutationFn: () => mergeParties(base, { sourcePartyId: sourceId, sourceVersion: src?.version ?? 1, targetPartyId: targetId, reason: reason.trim() }, key.get()),
    retry: false, onSuccess: () => { setSourceId(''); setTargetId(''); setReason(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('mdm', 'parties') }); },
  });
  if (!scope.can('mdm.party.merge')) return <PermissionDeniedState />;
  const active = (query.data?.items ?? []).filter((p) => p.status === 'active');
  return <section className="mx-auto mt-3 max-w-3xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('masterData.mergeTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('masterData.mergeDesc')}</p></div>
    <TenantScopeLabel />
    <div className="space-y-4 rounded-surface border border-line bg-surface p-5">
      <Field label={t('masterData.sourceParty')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={sourceId} onChange={(e) => { setSourceId(e.target.value); key.rotate(); }}><option value="">—</option>{active.map((p) => <option key={p.id} value={p.id}>{p.code} — {p.legalName}</option>)}</select></Field>
      <Field label={t('masterData.targetParty')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={targetId} onChange={(e) => { setTargetId(e.target.value); key.rotate(); }}><option value="">—</option>{active.filter((p) => p.id !== sourceId).map((p) => <option key={p.id} value={p.id}>{p.code} — {p.legalName}</option>)}</select></Field>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}
      <Button variant="primary" pending={mutation.isPending} disabled={!sourceId || !targetId || !reason.trim()} onClick={() => mutation.mutate()}>{t('masterData.mergeAction')}</Button>
    </div>
  </section>;
}
