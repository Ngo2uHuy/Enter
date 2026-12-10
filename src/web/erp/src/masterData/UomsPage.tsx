import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError, TenantScopeLabel } from '../identity/IdentityShared';
import { createUom, listUoms } from './api';

export function UomsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const [open, setOpen] = useState(false);
  const query = useQuery({ queryKey: scope.key('mdm', 'uoms'), queryFn: ({ signal }) => listUoms(base, signal), enabled: scope.can('mdm.uom.view') });
  if (!scope.can('mdm.uom.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('masterData.uomsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('masterData.uomsDesc')}</p></div>
      {scope.can('mdm.uom.configure') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('masterData.createUom')}</Button> : null}
    </div>
    <TenantScopeLabel />
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((u) => <article key={u.id} className="p-4">
        <h2 className="font-medium">{u.code} — {u.name}</h2><p className="text-xs text-fg-muted">{u.category} · {t('masterData.precision')}: {u.decimalPrecision}</p>
      </article>)}</div> : <EmptyState title={t('masterData.noUoms')} />}
    {open ? <CreateUomDialog onClose={() => setOpen(false)} onSaved={() => { setOpen(false); void client.invalidateQueries({ queryKey: scope.key('mdm', 'uoms') }); }} /> : null}
  </section>;
}

function CreateUomDialog({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [precision, setPrecision] = useState('0');
  const mutation = useMutation({ mutationFn: () => createUom(tenantBasePath(scope.tenantId), { code: code.trim(), name: name.trim(), category: 'unit', decimalPrecision: Number.parseInt(precision, 10) }, key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('masterData.createUom')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!code.trim() || !name.trim()} onClick={() => mutation.mutate()}>{t('common.save')}</Button></>}>
    <div className="space-y-3"><Field label={t('foundation.code')} required><Input value={code} maxLength={50} disabled={locked} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.name')} required><Input value={name} maxLength={100} disabled={locked} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('masterData.precision')} required><Input type="number" min={0} max={8} value={precision} disabled={locked} onChange={(e) => setPrecision(e.target.value)} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}
