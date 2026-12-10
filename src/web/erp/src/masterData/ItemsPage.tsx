import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError, TenantScopeLabel } from '../identity/IdentityShared';
import { createItem, listItems, listUoms } from './api';

export function ItemsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const [open, setOpen] = useState(false);
  const query = useQuery({ queryKey: scope.key('mdm', 'items'), queryFn: ({ signal }) => listItems(base, signal), enabled: scope.can('mdm.item.view') });
  if (!scope.can('mdm.item.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('masterData.itemsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('masterData.itemsDesc')}</p></div>
      {scope.can('mdm.item.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('masterData.createItem')}</Button> : null}
    </div>
    <TenantScopeLabel />
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((i) => <article key={i.id} className="p-4">
        <h2 className="font-medium">{i.sku} — {i.name} ({i.status})</h2>
        <p className="text-xs text-fg-muted">{i.itemType} · {i.baseUomCode} · {i.valuationMethod}</p>
      </article>)}</div> : <EmptyState title={t('masterData.noItems')} />}
    {open ? <CreateItemDialog onClose={() => setOpen(false)} onSaved={() => { setOpen(false); void client.invalidateQueries({ queryKey: scope.key('mdm', 'items') }); }} /> : null}
  </section>;
}

function CreateItemDialog({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = tenantBasePath(scope.tenantId);
  const key = useIdempotencyKey();
  const [sku, setSku] = useState('');
  const [name, setName] = useState('');
  const [uomId, setUomId] = useState('');
  const uoms = useQuery({ queryKey: scope.key('mdm', 'uoms'), queryFn: ({ signal }) => listUoms(base, signal) });
  const mutation = useMutation({ mutationFn: () => createItem(base, { sku: sku.trim(), name: name.trim(), itemType: 'goods', categoryCode: null, baseUomId: uomId, valuationMethod: 'moving_average', defaultInventoryRole: 'inventory_goods', defaultRevenueRole: 'revenue', defaultCogsRole: 'cogs', status: 'active' }, key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('masterData.createItem')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!sku.trim() || !name.trim() || !uomId} onClick={() => mutation.mutate()}>{t('common.save')}</Button></>}>
    <div className="space-y-3"><Field label={t('masterData.sku')} required><Input value={sku} maxLength={50} disabled={locked} onChange={(e) => { setSku(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.name')} required><Input value={name} maxLength={200} disabled={locked} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('masterData.baseUom')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={uomId} disabled={locked} onChange={(e) => setUomId(e.target.value)}><option value="">—</option>{(uoms.data?.items ?? []).map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}</select></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}
