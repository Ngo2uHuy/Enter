import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useDirtyGuard } from '../context/DirtyGuard';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { createLocation, createWarehouse, listLocations, listWarehouses, type Warehouse } from './api';

export function WarehousesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const [open, setOpen] = useState(false);
  const [selected, setSelected] = useState<Warehouse | null>(null);
  const query = useQuery({ queryKey: scope.key('fnd', 'warehouses'), queryFn: ({ signal }) => listWarehouses(base, signal), enabled: scope.can('fnd.warehouse.view') });
  if (!scope.can('fnd.warehouse.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('foundation.warehouseTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('foundation.warehouseDesc')}</p></div>
      {scope.can('fnd.warehouse.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('foundation.createWarehouse')}</Button> : null}
    </div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((w) => <article key={w.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{w.code} — {w.name}</h2><p className="text-xs text-fg-muted">{w.warehouseType}{w.orgUnitCode ? ` · ${w.orgUnitCode}` : ''} · {w.state}</p></div>
        <Button onClick={() => setSelected(w)}>{t('foundation.addLocation')}</Button>
      </article>)}</div> : <EmptyState title={t('foundation.noWarehouses')} />}
    {open ? <CreateWarehouseDialog onClose={() => setOpen(false)} onSaved={() => { setOpen(false); void client.invalidateQueries({ queryKey: scope.key('fnd', 'warehouses') }); }} /> : null}
    {selected ? <LocationsDialog warehouse={selected} canCreate={scope.can('fnd.warehouse.create')} onClose={() => setSelected(null)} /> : null}
  </section>;
}

function CreateWarehouseDialog({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [warehouseType, setWarehouseType] = useState('standard');
  const mutation = useMutation({
    mutationFn: () => createWarehouse(companyBasePath(scope.tenantId, scope.companyId), { code: code.trim(), name: name.trim(), orgUnitId: null, warehouseType, allowNegativeStock: false, state: 'active' }, key.get()),
    retry: false, onSuccess: onSaved,
  });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(Boolean(code.trim() || name.trim()), locked);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('foundation.createWarehouse')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!code.trim() || !name.trim()} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'common.save')}</Button></>}>
    <div className="space-y-3">
      <Field label={t('foundation.code')} required><Input value={code} maxLength={50} disabled={locked} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.name')} required><Input value={name} maxLength={200} disabled={locked} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.warehouseType')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={warehouseType} disabled={locked} onChange={(e) => setWarehouseType(e.target.value)}>
        <option value="standard">standard</option><option value="transit">transit</option><option value="quarantine">quarantine</option><option value="consignment">consignment</option></select></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}
    </div>
  </Dialog>;
}

function LocationsDialog({ warehouse, canCreate, onClose }: { warehouse: Warehouse; canCreate: boolean; onClose: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const query = useQuery({ queryKey: scope.key('fnd', 'locations', warehouse.id), queryFn: ({ signal }) => listLocations(base, warehouse.id, signal) });
  const mutation = useMutation({
    mutationFn: () => createLocation(base, warehouse.id, { code: code.trim(), name: name.trim(), locationType: 'storage' }, key.get()),
    retry: false, onSuccess: () => { setCode(''); setName(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fnd', 'locations', warehouse.id) }); },
  });
  return <Dialog open onOpenChange={(o) => { if (!o) onClose(); }} title={`${warehouse.code} — ${warehouse.name}`} footer={<Button onClick={onClose}>{t('common.cancel')}</Button>}>
    <div className="space-y-4">
      {query.isPending ? <LoadingState /> : query.data?.items.length ? <ul className="divide-y divide-line rounded-control border border-line">{query.data.items.map((l) => <li key={l.id} className="px-3 py-2 text-sm">{l.code} — {l.name} ({l.locationType})</li>)}</ul> : null}
      {canCreate ? <div className="space-y-2 border-t border-line pt-3">
        <Field label={t('foundation.code')} required><Input value={code} maxLength={50} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('foundation.name')} required><Input value={name} maxLength={200} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
        {mutation.isError ? <IamMutationError error={mutation.error} /> : null}
        <Button variant="primary" pending={mutation.isPending} disabled={!code.trim() || !name.trim()} onClick={() => mutation.mutate()}>{t('foundation.addLocation')}</Button>
      </div> : null}
    </div>
  </Dialog>;
}
