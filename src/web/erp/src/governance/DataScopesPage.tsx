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
import { listOrgUnits, listWarehouses } from '../foundation/api';
import { createDataScope, listDataScopes, revokeDataScope, type DataScopeGrant } from './api';

export function DataScopesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const [open, setOpen] = useState(false);
  const [revokeTarget, setRevokeTarget] = useState<DataScopeGrant | null>(null);
  const query = useQuery({ queryKey: scope.key('gov', 'scopes'), queryFn: ({ signal }) => listDataScopes(base, signal), enabled: scope.can('iam.scope.view') });
  const refresh = () => { void client.invalidateQueries({ queryKey: scope.key('gov', 'scopes') }); };
  if (!scope.can('iam.scope.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('governance.scopesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('governance.scopesDesc')}</p></div>
      {scope.can('iam.scope.configure') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('governance.grantScope')}</Button> : null}
    </div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((item) => <article key={item.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div className="space-y-1"><h2 className="font-medium">{item.memberName} · {item.scopeKind}</h2>
          <p className="text-xs text-fg-muted">{item.warehouseCode ?? item.orgUnitCode ?? 'own'} · {item.state} · {item.reason}</p></div>
        {item.state === 'active' && scope.can('iam.scope.configure') ? <Button variant="danger" onClick={() => setRevokeTarget(item)}>{t('governance.revokeScope')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('governance.noScopes')} />}
    {open ? <GrantScopeDialog onClose={() => setOpen(false)} onSaved={() => { setOpen(false); refresh(); }} /> : null}
    {revokeTarget ? <RevokeScopeDialog target={revokeTarget} onClose={() => setRevokeTarget(null)} onSaved={() => { setRevokeTarget(null); refresh(); }} /> : null}
  </section>;
}

function GrantScopeDialog({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [membershipId, setMembershipId] = useState('');
  const [scopeKind, setScopeKind] = useState<'warehouse' | 'branch' | 'own'>('warehouse');
  const [targetId, setTargetId] = useState('');
  const [reason, setReason] = useState('');
  const whQuery = useQuery({ queryKey: scope.key('fnd', 'warehouses'), queryFn: ({ signal }) => listWarehouses(base, signal), enabled: scopeKind === 'warehouse' });
  const orgQuery = useQuery({ queryKey: scope.key('fnd', 'org-units', ''), queryFn: ({ signal }) => listOrgUnits(base, undefined, signal), enabled: scopeKind === 'branch' });
  const mutation = useMutation({
    mutationFn: () => createDataScope(base, {
      membershipId: membershipId.trim(), scopeKind,
      orgUnitId: scopeKind === 'branch' ? targetId : null,
      warehouseId: scopeKind === 'warehouse' ? targetId : null, reason: reason.trim(),
    }, key.get()),
    retry: false, onSuccess: onSaved,
  });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(Boolean(membershipId.trim() || reason.trim()), locked);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('governance.grantScope')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!membershipId.trim() || !reason.trim() || (scopeKind !== 'own' && !targetId)} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'common.save')}</Button></>}>
    <div className="space-y-3">
      <Field label={t('iam.members.membershipId')} required><Input value={membershipId} disabled={locked} onChange={(e) => { setMembershipId(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('governance.scopeKind')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={scopeKind} disabled={locked} onChange={(e) => { setScopeKind(e.target.value as 'warehouse' | 'branch' | 'own'); setTargetId(''); key.rotate(); }}>
        <option value="warehouse">warehouse</option><option value="branch">branch</option><option value="own">own</option></select></Field>
      {scopeKind === 'warehouse' ? <Field label={t('foundation.warehouseTitle')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={targetId} disabled={locked} onChange={(e) => setTargetId(e.target.value)}><option value="">—</option>{(whQuery.data?.items ?? []).map((w) => <option key={w.id} value={w.id}>{w.code} — {w.name}</option>)}</select></Field> : null}
      {scopeKind === 'branch' ? <Field label={t('foundation.orgTitle')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={targetId} disabled={locked} onChange={(e) => setTargetId(e.target.value)}><option value="">—</option>{(orgQuery.data?.items ?? []).map((o) => <option key={o.id} value={o.id}>{o.code} — {o.name}</option>)}</select></Field> : null}
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}
    </div>
  </Dialog>;
}

function RevokeScopeDialog({ target, onClose, onSaved }: { target: DataScopeGrant; onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const mutation = useMutation({ mutationFn: () => revokeDataScope(companyBasePath(scope.tenantId, scope.companyId), target, reason.trim(), key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('governance.revokeScope')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="danger" pending={mutation.isPending} disabled={!reason.trim()} onClick={() => mutation.mutate()}>{t('common.confirm')}</Button></>}>
    <div className="space-y-3"><p className="text-sm">{target.memberName} · {target.scopeKind} ({target.warehouseCode ?? target.orgUnitCode ?? 'own'})</p>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}
