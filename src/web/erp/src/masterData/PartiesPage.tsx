import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError, TenantScopeLabel } from '../identity/IdentityShared';
import { createParty, listParties } from './api';

export function PartiesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const [open, setOpen] = useState(false);
  const query = useQuery({ queryKey: scope.key('mdm', 'parties'), queryFn: ({ signal }) => listParties(base, signal), enabled: scope.can('mdm.party.view') });
  if (!scope.can('mdm.party.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('masterData.partiesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('masterData.partiesDesc')}</p></div>
      {scope.can('mdm.party.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('masterData.createParty')}</Button> : null}
    </div>
    <TenantScopeLabel />
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((p) => <article key={p.id} className="space-y-1 p-4">
        <h2 className="font-medium">{p.code} — {p.legalName} ({p.status})</h2>
        <p className="text-xs text-fg-muted">{[p.isCustomer ? t('masterData.customer') : null, p.isSupplier ? t('masterData.supplier') : null, p.taxId ? `MST ${p.taxId}` : null].filter(Boolean).join(' · ')}</p>
      </article>)}</div> : <EmptyState title={t('masterData.noParties')} />}
    {open ? <CreatePartyDialog onClose={() => setOpen(false)} onSaved={() => { setOpen(false); void client.invalidateQueries({ queryKey: scope.key('mdm', 'parties') }); }} /> : null}
  </section>;
}

function CreatePartyDialog({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [code, setCode] = useState('');
  const [legalName, setLegalName] = useState('');
  const [isCustomer, setIsCustomer] = useState(true);
  const [isSupplier, setIsSupplier] = useState(false);
  const [taxId, setTaxId] = useState('');
  const mutation = useMutation({
    mutationFn: () => createParty(tenantBasePath(scope.tenantId), { code: code.trim(), legalName: legalName.trim(), partyKind: 'organization', isCustomer, isSupplier, taxId: taxId.trim() || null, nationalId: null, addressLine: null, adminUnitCode: null, status: 'active' }, key.get()),
    retry: false, onSuccess: onSaved,
  });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('masterData.createParty')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!code.trim() || !legalName.trim() || (!isCustomer && !isSupplier)} onClick={() => mutation.mutate()}>{t('common.save')}</Button></>}>
    <div className="space-y-3"><TenantScopeLabel />
      <Field label={t('foundation.code')} required><Input value={code} maxLength={50} disabled={locked} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.name')} required><Input value={legalName} maxLength={200} disabled={locked} onChange={(e) => { setLegalName(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.taxCode')}><Input value={taxId} maxLength={64} disabled={locked} onChange={(e) => { setTaxId(e.target.value); key.rotate(); }} /></Field>
      <div className="flex gap-4 text-sm">
        <label className="flex min-h-11 items-center gap-2"><input type="checkbox" checked={isCustomer} onChange={(e) => setIsCustomer(e.target.checked)} /><span>{t('masterData.customer')}</span></label>
        <label className="flex min-h-11 items-center gap-2"><input type="checkbox" checked={isSupplier} onChange={(e) => setIsSupplier(e.target.checked)} /><span>{t('masterData.supplier')}</span></label>
      </div>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}
