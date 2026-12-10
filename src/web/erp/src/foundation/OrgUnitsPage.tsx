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
import { createOrgUnit, listOrgUnits, type OrgUnit } from './api';

export function OrgUnitsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const [asOf, setAsOf] = useState('');
  const [open, setOpen] = useState(false);
  const query = useQuery({ queryKey: scope.key('fnd', 'org-units', asOf), queryFn: ({ signal }) => listOrgUnits(base, asOf || undefined, signal), enabled: scope.can('fnd.org_unit.view') });
  if (!scope.can('fnd.org_unit.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('foundation.orgTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('foundation.orgDesc')}</p></div>
      {scope.can('fnd.org_unit.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('foundation.createOrg')}</Button> : null}
    </div>
    <div className="max-w-xs"><Field label={t('foundation.asOf')}><Input type="date" value={asOf} onChange={(e) => setAsOf(e.target.value)} /></Field></div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((u) => <article key={u.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div className="space-y-1"><h2 className="font-medium">{u.code} — {u.name}</h2>
          <p className="text-xs text-fg-muted">{u.unitType}{u.parentCode ? ` · ${t('foundation.parent')}: ${u.parentCode}` : ''} · {u.effectiveFrom} – {u.effectiveTo ?? t('iam.members.openEnded')}</p></div>
        <span className="text-xs text-fg-muted">{u.state}</span>
      </article>)}</div> : <EmptyState title={t('foundation.noOrgUnits')} />}
    {open ? <CreateOrgUnitDialog parents={query.data?.items ?? []} onClose={() => setOpen(false)} onSaved={() => { setOpen(false); void client.invalidateQueries({ queryKey: scope.key('fnd', 'org-units') }); }} /> : null}
  </section>;
}

function CreateOrgUnitDialog({ parents, onClose, onSaved }: { parents: OrgUnit[]; onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [unitType, setUnitType] = useState('branch');
  const [parentId, setParentId] = useState('');
  const [effectiveFrom, setEffectiveFrom] = useState(new Date().toISOString().slice(0, 10));
  const mutation = useMutation({
    mutationFn: () => createOrgUnit(companyBasePath(scope.tenantId, scope.companyId), {
      code: code.trim(), name: name.trim(), unitType, parentId: parentId || null, taxRegistration: null, state: 'active', effectiveFrom, effectiveTo: null,
    }, key.get()),
    retry: false, onSuccess: onSaved,
  });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(Boolean(code.trim() || name.trim()), locked);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('foundation.createOrg')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!code.trim() || !name.trim()} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'common.save')}</Button></>}>
    <div className="space-y-3">
      <Field label={t('foundation.code')} required><Input value={code} maxLength={50} disabled={locked} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.name')} required><Input value={name} maxLength={200} disabled={locked} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.unitType')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={unitType} disabled={locked} onChange={(e) => setUnitType(e.target.value)}>
        <option value="branch">branch</option><option value="site">site</option><option value="department">department</option><option value="cost_center">cost_center</option></select></Field>
      <Field label={t('foundation.parent')}><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={parentId} disabled={locked} onChange={(e) => setParentId(e.target.value)}>
        <option value="">—</option>{parents.map((p) => <option key={p.id} value={p.id}>{p.code} — {p.name}</option>)}</select></Field>
      <Field label={t('foundation.effectiveFrom')} required><Input type="date" value={effectiveFrom} disabled={locked} onChange={(e) => setEffectiveFrom(e.target.value)} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}
    </div>
  </Dialog>;
}
