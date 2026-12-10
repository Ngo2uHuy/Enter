import { useMutation, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, ConfirmDialog, Dialog, ErrorState, Field, Input, LoadingState, cn } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';
import { useDirtyGuard } from '../context/DirtyGuard';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { createInvitation, roles, type CreatedInvitation, type IamMember, type IamRole } from './api';
import { IamMutationError, TenantScopeLabel } from './IdentityShared';

function InitialRoleSection({ role, companyId, locked, onRole, onCompany }: {
  role: IamRole | null; companyId: string | null; locked: boolean; onRole: (r: IamRole | null) => void; onCompany: (c: string | null) => void;
}) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const base = tenantBasePath(scope.tenantId);
  const [after, setAfter] = useState<string>();
  const query = useQuery({ queryKey: scope.key('iam', 'invite-role-picker', after), queryFn: ({ signal }) => roles(base, after, signal) });
  const companies = session.memberships.find((m) => m.tenantId === scope.tenantId)?.companies ?? [];
  return <fieldset disabled={locked} className="space-y-2"><legend className="text-sm font-medium">{t('iam.invitations.initialRole')}</legend>
    {role ? <div className="flex flex-wrap items-center justify-between gap-2 text-sm"><span>{role.code} — {role.name}</span><Button onClick={() => onRole(null)}>{t('iam.invitations.noInitialRole')}</Button></div> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} /> : <>
      <div className="max-h-36 overflow-y-auto rounded-control border border-line">{query.data.items.filter((r) => r.state === 'active' && r.policyVersion > 0).map((item) => <button type="button" key={item.id} aria-pressed={role?.id === item.id} className={cn('block min-h-11 w-full border-b border-line px-3 py-2 text-left text-sm last:border-b-0 hover:bg-muted', role?.id === item.id && 'bg-accent-soft text-accent')} onClick={() => onRole(item)}>{item.code} — {item.name}</button>)}</div>
      <div className="flex gap-2">{after ? <Button onClick={() => setAfter(undefined)}>{t('iam.firstPage')}</Button> : null}{query.data.nextCursor ? <Button onClick={() => setAfter(query.data.nextCursor ?? undefined)}>{t('iam.nextPage')}</Button> : null}</div></>}
    {role ? <><Field label={t('iam.grants.scope')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={companyId ?? 'tenant'} disabled={locked} onChange={(e) => onCompany(e.target.value === 'tenant' ? null : e.target.value)}>
      {companies.map((c) => <option key={c.id} value={c.id}>{c.code} — {c.name}</option>)}<option value="tenant">{t('iam.grants.tenantWide')}</option></select></Field>
      <p className="text-xs text-fg-muted">{t('iam.invitations.sensitiveNotice')}</p></> : null}
  </fieldset>;
}

export function InviteMemberDialog({ target, onClose, onCreated }: { target?: IamMember; onClose: () => void; onCreated: (created: CreatedInvitation) => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const canAssignRole = scope.can('iam.grant.assign') && scope.can('iam.role.view');
  const [email, setEmail] = useState('');
  const [displayName, setDisplayName] = useState(target?.displayName ?? '');
  const [expiryHours, setExpiryHours] = useState('72');
  const [role, setRole] = useState<IamRole | null>(null);
  const [companyId, setCompanyId] = useState<string | null>(scope.companyId);
  const [reason, setReason] = useState('');
  const [dirty, setDirty] = useState(false);
  const [discard, setDiscard] = useState(false);
  const parsedHours = Number.parseInt(expiryHours, 10);
  const validHours = Number.isInteger(parsedHours) && parsedHours >= 1 && parsedHours <= 168;
  const mutation = useMutation({
    mutationFn: () => createInvitation(tenantBasePath(scope.tenantId), {
      recipientEmail: email.trim(), recipientDisplayName: displayName.trim() || null,
      targetMembershipId: target?.id ?? null, targetMembershipVersion: target?.version ?? null,
      initialRoleId: role?.id ?? null, initialRolePolicyVersion: role?.policyVersion ?? null,
      initialCompanyId: role ? companyId : null, effectiveFrom: null, effectiveTo: null,
      expiresInHours: parsedHours, reason: reason.trim(),
    }, key.get()),
    retry: false, onSuccess: onCreated,
  });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(dirty, locked);
  const edit = () => { setDirty(true); key.rotate(); mutation.reset(); };
  const close = () => { if (locked) return; if (dirty) setDiscard(true); else onClose(); };
  const canSubmit = !mutation.isPending && (isUncertainMutationOutcome(mutation.error) || (Boolean(email.trim()) && Boolean(reason.trim()) && validHours));
  return <><Dialog open onOpenChange={(open) => { if (!open) close(); }} title={t(target ? 'iam.invitations.recoverTitle' : 'iam.invitations.invite')} description={t(target ? 'iam.invitations.recoverHint' : 'iam.invitations.inviteHint')}
    footer={<><Button disabled={locked} onClick={close}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!canSubmit} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'iam.invitations.submit')}</Button></>}>
    <div className="space-y-4"><TenantScopeLabel />
      {target ? <p className="text-sm text-fg-muted">{target.displayName} · {target.userId} · {t('iam.members.version')} {target.version}</p> : null}
      <Field label={t('iam.invitations.email')} required><Input type="email" value={email} maxLength={254} disabled={locked} onChange={(e) => { edit(); setEmail(e.target.value); }} /></Field>
      <div className="grid gap-3 sm:grid-cols-2"><Field label={t('iam.invitations.displayName')}><Input value={displayName} maxLength={200} disabled={locked} onChange={(e) => { edit(); setDisplayName(e.target.value); }} /></Field>
        <Field label={t('iam.invitations.expiryHours')} required><Input type="number" min={1} max={168} value={expiryHours} disabled={locked} onChange={(e) => { edit(); setExpiryHours(e.target.value); }} /></Field></div>
      {canAssignRole ? <InitialRoleSection role={role} companyId={companyId} locked={locked} onRole={(r) => { edit(); setRole(r); }} onCompany={(c) => { edit(); setCompanyId(c); }} /> : null}
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { edit(); setReason(e.target.value); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog><ConfirmDialog open={discard} onCancel={() => setDiscard(false)} onConfirm={onClose} title={t('configuration.discardTitle')} description={t('configuration.discardDescription')} confirmLabel={t('common.confirm')} destructive /></>;
}
