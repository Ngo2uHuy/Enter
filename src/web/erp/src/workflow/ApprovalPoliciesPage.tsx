import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approvePolicy, listPolicies, proposePolicy, type ApprovalPolicyDto } from './api';

export function ApprovalPoliciesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [docType, setDocType] = useState('journal');
  const [n1, setN1] = useState('50000000');
  const [n2, setN2] = useState('500000000');
  const [reason, setReason] = useState('');
  const query = useQuery({ queryKey: scope.key('wfl', 'policies'), queryFn: ({ signal }) => listPolicies(base, signal), enabled: scope.can('wfl.policy.configure') });
  const createMut = useMutation({ mutationFn: () => proposePolicy(base, { documentType: docType.trim(), currencyCode: 'VND', n0Amount: '0', n1Amount: n1.trim(), n2Amount: n2.trim(), level1RoleCode: 'KTT', level2RoleCode: 'GD', level3RoleCode: 'ApproverL3', requireStepUpAboveN1: true, reason: reason.trim() }, key.get()), retry: false, onSuccess: () => { setOpen(false); setReason(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('wfl', 'policies') }); } });
  const appMut = useMutation({ mutationFn: (p: ApprovalPolicyDto) => approvePolicy(base, p, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('wfl', 'policies') }); } });
  if (!scope.can('wfl.policy.configure')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('workflow.policiesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('workflow.policiesDesc')}</p></div>
      <Button variant="primary" onClick={() => setOpen(true)}>{t('workflow.proposePolicy')}</Button>
    </div>
    {appMut.isError ? <IamMutationError error={appMut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((p) => <article key={p.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{p.documentType} · rev {p.revision} ({p.status})</h2>
          <p className="text-xs text-fg-muted">N0={p.n0Amount} · N1={p.n1Amount} · N2={p.n2Amount} {p.currencyCode} · {p.level1RoleCode} → {p.level2RoleCode} → {p.level3RoleCode}</p></div>
        {p.status === 'pending_approval' ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(p)}>{t('workflow.approvePolicy')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('workflow.noPolicies')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('workflow.proposePolicy')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={createMut.isPending} disabled={!docType.trim() || !reason.trim()} onClick={() => createMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('workflow.documentType')} required><Input value={docType} onChange={(e) => { setDocType(e.target.value); key.rotate(); }} /></Field>
        <div className="grid gap-3 sm:grid-cols-2"><Field label="N1 (VND)" required><Input value={n1} onChange={(e) => { setN1(e.target.value); key.rotate(); }} /></Field>
          <Field label="N2 (VND)" required><Input value={n2} onChange={(e) => { setN2(e.target.value); key.rotate(); }} /></Field></div>
        <Field label={t('iam.reason')} required><Input value={reason} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
        {createMut.isError ? <IamMutationError error={createMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
