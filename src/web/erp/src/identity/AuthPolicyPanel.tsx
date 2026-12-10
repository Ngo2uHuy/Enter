import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, ConfirmDialog, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, Notice } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';
import { useDirtyGuard } from '../context/DirtyGuard';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { approveAuthPolicyChange, getAuthPolicy, listAuthPolicyChanges, saveAuthPolicy, type IamAuthPolicy, type IamAuthPolicyChange } from './api';
import { IamMutationError, TenantScopeLabel } from './IdentityShared';

export function AuthPolicyPanel() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const [beforeRev, setBeforeRev] = useState<string>();
  const [approveTarget, setApproveTarget] = useState<IamAuthPolicyChange | null>(null);
  const policyQuery = useQuery({ queryKey: scope.key('iam', 'auth-policy'), queryFn: ({ signal }) => getAuthPolicy(base, signal) });
  const changesQuery = useQuery({ queryKey: scope.key('iam', 'auth-policy-changes', beforeRev), queryFn: ({ signal }) => listAuthPolicyChanges(base, beforeRev, signal) });
  const stepUpUrl = `/bff/step-up?returnUrl=${encodeURIComponent(window.location.pathname + window.location.search)}`;
  const refresh = () => {
    void client.invalidateQueries({ queryKey: scope.key('iam', 'auth-policy') });
    void client.invalidateQueries({ queryKey: scope.key('iam', 'auth-policy-changes') });
  };
  if (policyQuery.isPending) return <LoadingState />;
  if (policyQuery.isError) return <ErrorState problem={isApiError(policyQuery.error) ? policyQuery.error.toProblem() : null} onRetry={() => void policyQuery.refetch()} />;
  const current = policyQuery.data;
  return <div className="space-y-5">
    <div className="flex flex-wrap items-center justify-between gap-3 rounded-surface border border-line bg-surface p-4">
      <div><h2 className="font-semibold">{t('iam.authPolicy.title')}</h2><p className="text-sm text-fg-muted">{t('iam.authPolicy.description')}</p></div>
      <a href={stepUpUrl} className="inline-flex min-h-11 items-center rounded-control border border-line px-4 text-sm font-medium hover:bg-muted">{t('iam.sessions.stepUp')}</a>
    </div>
    <AuthPolicyForm key={`${current.version}/${current.policyVersion}`} current={current} canConfigure={scope.can('iam.auth_policy.configure')} onSaved={refresh} />
    <section className="space-y-3"><h3 className="text-base font-semibold">{t('iam.authPolicy.changes')}</h3>
      {changesQuery.isPending ? <LoadingState /> : changesQuery.isError ? <ErrorState problem={isApiError(changesQuery.error) ? changesQuery.error.toProblem() : null} onRetry={() => void changesQuery.refetch()} />
        : changesQuery.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{changesQuery.data.items.map((item) => <article key={item.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
          <div className="min-w-0 space-y-1 text-sm">
            <p className="font-medium">#{item.revision} · {t(`iam.states.${item.status}`, { defaultValue: item.status })}</p>
            <p className="text-xs text-fg-muted">MFA all: {item.requireMfaAllUsers ? 'ON' : 'OFF'} · Step-up: {item.stepUpMaxAgeMinutes}m · Idle: {item.sessionIdleMinutes}m · Max: {item.sessionAbsoluteHours}h</p>
            <p className="text-xs text-fg-muted">{t('iam.reason')}: {item.reason}</p>
          </div>
          {item.status === 'pending_approval' && item.revision === current.lastRevision && item.proposedBy !== session.user.id && scope.can('iam.grant.approve_sensitive')
            ? <Button variant="primary" onClick={() => setApproveTarget(item)}>{t('iam.authPolicy.approve')}</Button> : null}
        </article>)}</div> : <EmptyState title={t('iam.authPolicy.noChanges')} />}
      {changesQuery.data ? <div className="flex gap-2">{beforeRev ? <Button onClick={() => setBeforeRev(undefined)}>{t('iam.latest')}</Button> : null}{changesQuery.data.nextCursor ? <Button onClick={() => setBeforeRev(changesQuery.data.nextCursor ?? undefined)}>{t('iam.older')}</Button> : null}</div> : null}
    </section>
    {approveTarget ? <ApprovePolicyDialog current={current} change={approveTarget} onClose={() => setApproveTarget(null)} onSaved={() => { setApproveTarget(null); refresh(); }} /> : null}
  </div>;
}

function AuthPolicyForm({ current, canConfigure, onSaved }: { current: IamAuthPolicy; canConfigure: boolean; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [mfaAll, setMfaAll] = useState(current.requireMfaAllUsers);
  const [stepUp, setStepUp] = useState(String(current.stepUpMaxAgeMinutes));
  const [idle, setIdle] = useState(String(current.sessionIdleMinutes));
  const [abs, setAbs] = useState(String(current.sessionAbsoluteHours));
  const [reason, setReason] = useState('');
  const [dirty, setDirty] = useState(false);
  const parsedStepUp = Number.parseInt(stepUp, 10);
  const parsedIdle = Number.parseInt(idle, 10);
  const parsedAbs = Number.parseInt(abs, 10);
  const valid = Number.isInteger(parsedStepUp) && parsedStepUp >= 1 && parsedStepUp <= 30
    && Number.isInteger(parsedIdle) && parsedIdle >= 5 && parsedIdle <= 240
    && Number.isInteger(parsedAbs) && parsedAbs >= 1 && parsedAbs <= 24 && parsedIdle <= parsedAbs * 60;
  const relaxing = (current.requireMfaAllUsers && !mfaAll) || parsedStepUp > current.stepUpMaxAgeMinutes
    || parsedIdle > current.sessionIdleMinutes || parsedAbs > current.sessionAbsoluteHours;
  const mutation = useMutation({
    mutationFn: () => saveAuthPolicy(tenantBasePath(scope.tenantId), current, {
      requireMfaAdminFinance: true, requireMfaAllUsers: mfaAll, stepUpMaxAgeMinutes: parsedStepUp,
      sessionIdleMinutes: parsedIdle, sessionAbsoluteHours: parsedAbs, reason: reason.trim(),
    }, key.get()),
    retry: false, onSuccess: () => { setDirty(false); setReason(''); onSaved(); },
  });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(dirty, locked);
  const edit = () => { setDirty(true); key.rotate(); mutation.reset(); };
  return <div className="space-y-4 rounded-surface border border-line bg-surface p-5">
    <div className="space-y-1 text-sm">
      <label className="flex min-h-11 items-center gap-2"><input type="checkbox" checked disabled /><span>{t('iam.authPolicy.mfaAdmin')}</span></label>
      <p className="text-xs text-fg-muted">{t('iam.authPolicy.mfaAdminGuardrail')}</p>
      <label className="flex min-h-11 items-center gap-2"><input type="checkbox" checked={mfaAll} disabled={!canConfigure || locked} onChange={(e) => { edit(); setMfaAll(e.target.checked); }} /><span>{t('iam.authPolicy.mfaAll')}</span></label>
    </div>
    <div className="grid gap-3 sm:grid-cols-3">
      <Field label={t('iam.authPolicy.stepUpMinutes')} required><Input type="number" min={1} max={30} value={stepUp} disabled={!canConfigure || locked} onChange={(e) => { edit(); setStepUp(e.target.value); }} /></Field>
      <Field label={t('iam.authPolicy.idleMinutes')} required><Input type="number" min={5} max={240} value={idle} disabled={!canConfigure || locked} onChange={(e) => { edit(); setIdle(e.target.value); }} /></Field>
      <Field label={t('iam.authPolicy.absoluteHours')} required><Input type="number" min={1} max={24} value={abs} disabled={!canConfigure || locked} onChange={(e) => { edit(); setAbs(e.target.value); }} /></Field>
    </div>
    {canConfigure ? <>
      {relaxing ? <Notice tone="warning" title={t('iam.authPolicy.relaxNotice')}>{t('iam.authPolicy.stepUpRequired')}</Notice> : null}
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { edit(); setReason(e.target.value); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}
      <Button variant="primary" pending={mutation.isPending} disabled={mutation.isPending || (!isUncertainMutationOutcome(mutation.error) && (!valid || !reason.trim()))} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'iam.authPolicy.save')}</Button>
    </> : null}
  </div>;
}

function ApprovePolicyDialog({ current, change, onClose, onSaved }: { current: IamAuthPolicy; change: IamAuthPolicyChange; onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const [discard, setDiscard] = useState(false);
  const mutation = useMutation({ mutationFn: () => approveAuthPolicyChange(tenantBasePath(scope.tenantId), current, change, reason.trim(), key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(Boolean(reason.trim()), locked);
  const close = () => { if (locked) return; if (reason.trim()) setDiscard(true); else onClose(); };
  return <><Dialog open onOpenChange={(open) => { if (!open) close(); }} title={t('iam.authPolicy.approve')} description={t('iam.authPolicy.approveHint')}
    footer={<><Button disabled={locked} onClick={close}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!reason.trim()} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'common.confirm')}</Button></>}>
    <div className="space-y-4"><TenantScopeLabel /><p className="text-sm">#{change.revision} · MFA all: {change.requireMfaAllUsers ? 'ON' : 'OFF'} · Step-up: {change.stepUpMaxAgeMinutes}m · Idle: {change.sessionIdleMinutes}m · Max: {change.sessionAbsoluteHours}h</p>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { setReason(e.target.value); key.rotate(); mutation.reset(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog><ConfirmDialog open={discard} onCancel={() => setDiscard(false)} onConfirm={onClose} title={t('configuration.discardTitle')} description={t('configuration.discardDescription')} confirmLabel={t('common.confirm')} destructive /></>;
}
