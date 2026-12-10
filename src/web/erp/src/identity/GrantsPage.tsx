import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { tenantBasePath } from '@erp/api-client';
import { Button, ConfirmDialog, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState, cn, formatDate } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';
import { useDirtyGuard } from '../context/DirtyGuard';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { companyKeyPrefix } from '../api/queryKeys';
import { assignGrant, grants, members, reviewGrant, roles, type IamGrant, type IamMember, type IamRole } from './api';
import { IamMutationError, TenantScopeLabel } from './IdentityShared';

/** IAM-03: grant scope is explicit; picker pages stay bounded by the API keyset cursor. */
export function GrantsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const client = useQueryClient();
  const [searchParams, setSearchParams] = useSearchParams();
  const requestedCursor = searchParams.get('afterId');
  const after = requestedCursor && /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(requestedCursor) ? requestedCursor : undefined;
  const [create, setCreate] = useState(false);
  const [review, setReview] = useState<{ grant: IamGrant; action: 'approve' | 'revoke' } | null>(null);
  const query = useQuery({ queryKey: scope.key('iam', 'grants', after), queryFn: ({ signal }) => grants(tenantBasePath(scope.tenantId), after, signal), enabled: scope.can('iam.grant.view') });
  const refresh = () => { void client.invalidateQueries({ queryKey: scope.key('iam') }); void client.invalidateQueries({ queryKey: companyKeyPrefix(scope.tenantId, scope.companyId) }); };
  if (!scope.can('iam.grant.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3"><div><h1 className="text-2xl font-semibold tracking-tight">{t('iam.grants.title')}</h1><p className="mt-1 text-sm text-fg-muted">{t('iam.grants.description')}</p></div>
      {scope.can('iam.grant.assign') ? <Button variant="primary" onClick={() => setCreate(true)}>{t('iam.grants.assign')}</Button> : null}</div>
    <TenantScopeLabel />
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((grant) => {
        const stale = !grant.display || grant.display.currentRolePolicyVersion !== grant.rolePolicyVersion;
        return <article key={grant.id} className="flex flex-wrap items-center justify-between gap-3 p-4"><div className="min-w-0 space-y-1">
          <h2 className="font-medium">{grant.display?.memberName ?? grant.membershipId} · {grant.display ? `${grant.display.roleCode} — ${grant.display.roleName}` : grant.roleId}</h2>
          <p className="text-sm">{t('iam.grants.scope')}: {grant.companyId ? `${grant.display?.companyCode ?? grant.companyId}${grant.display?.companyName ? ` — ${grant.display.companyName}` : ''}` : t('iam.grants.tenantWide')} · {t(`iam.grants.states.${grant.state}`, { defaultValue: grant.state })}</p>
          <p className="text-xs text-fg-muted">{t('iam.policyVersion')} {grant.rolePolicyVersion} · {formatDate(grant.effectiveFrom, { locale: i18n.language, withTime: true })} – {grant.effectiveTo ? formatDate(grant.effectiveTo, { locale: i18n.language, withTime: true }) : t('iam.members.openEnded')}</p>
          <p className="text-sm text-fg-muted">{t('iam.reason')}: {grant.reason}</p>
          {stale && grant.state === 'pending_approval' ? <p className="text-sm text-fg-muted">{t('iam.grants.staleRole')}</p> : null}
          {grant.display?.revokedAt ? <p className="text-xs text-fg-muted">{t('iam.grants.revokedAt')}: {formatDate(grant.display.revokedAt, { locale: i18n.language, withTime: true })} · {grant.display.revokedReason}</p> : null}
        </div><div className="flex flex-wrap gap-2">
          {grant.state === 'pending_approval' && !stale && grant.proposedBy !== session.user.id && grant.userId !== session.user.id && scope.can('iam.grant.approve_sensitive') ? <Button onClick={() => setReview({ grant, action: 'approve' })}>{t('iam.grants.approve')}</Button> : null}
          {(grant.state === 'active' || grant.state === 'pending_approval') && scope.can('iam.grant.revoke') ? <Button variant="danger" onClick={() => setReview({ grant, action: 'revoke' })}>{t('iam.grants.revoke')}</Button> : null}
        </div></article>;
      })}</div> : <EmptyState title={t('iam.grants.empty')} />}
    {query.data ? <div className="flex gap-2">{after ? <Button onClick={() => setSearchParams({})}>{t('iam.firstPage')}</Button> : null}{query.data.nextCursor ? <Button onClick={() => setSearchParams({ afterId: query.data.nextCursor! })}>{t('iam.nextPage')}</Button> : null}</div> : null}
    {create ? <GrantEditor onClose={() => setCreate(false)} onSaved={() => { setCreate(false); refresh(); }} /> : null}
    {review ? <GrantReview key={`${review.grant.id}/${review.action}`} {...review} onClose={() => setReview(null)} onSaved={() => { setReview(null); refresh(); }} /> : null}
  </section>;
}

function GrantEditor({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const base = tenantBasePath(scope.tenantId);
  const key = useIdempotencyKey();
  const [memberAfter, setMemberAfter] = useState<string>();
  const [roleAfter, setRoleAfter] = useState<string>();
  const [member, setMember] = useState<IamMember | null>(null);
  const [role, setRole] = useState<IamRole | null>(null);
  const [companyId, setCompanyId] = useState<string | null>(scope.companyId);
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [reason, setReason] = useState('');
  const [dirty, setDirty] = useState(false);
  const [discard, setDiscard] = useState(false);
  const memberQuery = useQuery({ queryKey: scope.key('iam', 'member-picker', memberAfter), queryFn: ({ signal }) => members(base, memberAfter, signal) });
  const roleQuery = useQuery({ queryKey: scope.key('iam', 'role-picker', roleAfter), queryFn: ({ signal }) => roles(base, roleAfter, signal) });
  const mutation = useMutation({ mutationFn: () => assignGrant(base, {
    membershipId: member!.id, membershipVersion: member!.version, roleId: role!.id, rolePolicyVersion: role!.policyVersion,
    companyId, effectiveFrom: from ? new Date(from).toISOString() : null, effectiveTo: to ? new Date(to).toISOString() : null, reason: reason.trim(),
  }, key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(dirty, locked);
  const edit = () => { setDirty(true); key.rotate(); mutation.reset(); };
  const close = () => { if (locked) return; if (dirty) setDiscard(true); else onClose(); };
  const companies = session.memberships.find((m) => m.tenantId === scope.tenantId)?.companies ?? [];
  const validDates = (!from || Number.isFinite(Date.parse(from))) && (!to || (Number.isFinite(Date.parse(to)) && (!from || Date.parse(to) > Date.parse(from))));
  return <><Dialog open onOpenChange={(open) => { if (!open) close(); }} title={t('iam.grants.assign')} description={t('iam.grants.assignHint')}
    footer={<><Button disabled={locked} onClick={close}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={mutation.isPending || (!isUncertainMutationOutcome(mutation.error) && (!member || !role || !reason.trim() || !validDates || (companyId !== null && !companies.some((c) => c.id === companyId))))} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'iam.grants.submit')}</Button></>}>
    <div className="space-y-4"><TenantScopeLabel />
      <fieldset disabled={locked} className="space-y-2"><legend className="text-sm font-medium">{t('iam.grants.member')}</legend>
        {member ? <p className="text-sm">{member.displayName} · {member.userId} · {t('iam.grants.version')} {member.version}</p> : null}
        {memberQuery.isPending ? <LoadingState /> : memberQuery.isError ? <ErrorState problem={isApiError(memberQuery.error) ? memberQuery.error.toProblem() : null} onRetry={() => void memberQuery.refetch()} /> : <>
          <div className="max-h-40 overflow-y-auto rounded-control border border-line">{memberQuery.data.items.filter((item) => item.state === 'active' && item.userState === 'active' && item.userId !== session.user.id).map((item) => <button type="button" key={item.id} aria-pressed={member?.id === item.id} className={cn('block min-h-11 w-full border-b border-line px-3 py-2 text-left text-sm last:border-b-0 hover:bg-muted', member?.id === item.id && 'bg-accent-soft text-accent')} onClick={() => { edit(); setMember(item); }}>{item.displayName}<span className="block break-all text-xs text-fg-muted">{item.userId}</span></button>)}{!memberQuery.data.items.some((item) => item.state === 'active' && item.userState === 'active' && item.userId !== session.user.id) ? <p className="p-3 text-sm text-fg-muted">{t('iam.grants.noEligibleMembers')}</p> : null}</div>
          <div className="flex gap-2">{memberAfter ? <Button onClick={() => setMemberAfter(undefined)}>{t('iam.firstPage')}</Button> : null}{memberQuery.data.nextCursor ? <Button onClick={() => setMemberAfter(memberQuery.data.nextCursor ?? undefined)}>{t('iam.nextPage')}</Button> : null}</div></>}
      </fieldset>
      <fieldset disabled={locked} className="space-y-2"><legend className="text-sm font-medium">{t('iam.grants.role')}</legend>
        {role ? <p className="text-sm">{role.code} — {role.name} · {t('iam.policyVersion')} {role.policyVersion}</p> : null}
        {roleQuery.isPending ? <LoadingState /> : roleQuery.isError ? <ErrorState problem={isApiError(roleQuery.error) ? roleQuery.error.toProblem() : null} onRetry={() => void roleQuery.refetch()} /> : <>
          <div className="max-h-40 overflow-y-auto rounded-control border border-line">{roleQuery.data.items.filter((item) => item.state === 'active' && item.policyVersion > 0).map((item) => <button type="button" key={item.id} aria-pressed={role?.id === item.id} className={cn('block min-h-11 w-full border-b border-line px-3 py-2 text-left text-sm last:border-b-0 hover:bg-muted', role?.id === item.id && 'bg-accent-soft text-accent')} onClick={() => { edit(); setRole(item); }}>{item.code} — {item.name}</button>)}{!roleQuery.data.items.some((item) => item.state === 'active' && item.policyVersion > 0) ? <p className="p-3 text-sm text-fg-muted">{t('iam.grants.noEligibleRoles')}</p> : null}</div>
          <div className="flex gap-2">{roleAfter ? <Button onClick={() => setRoleAfter(undefined)}>{t('iam.firstPage')}</Button> : null}{roleQuery.data.nextCursor ? <Button onClick={() => setRoleAfter(roleQuery.data.nextCursor ?? undefined)}>{t('iam.nextPage')}</Button> : null}</div></>}
      </fieldset>
      <Field label={t('iam.grants.scope')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={companyId ?? 'tenant'} disabled={locked} onChange={(event) => { edit(); setCompanyId(event.target.value === 'tenant' ? null : event.target.value); }}>
        {companies.map((company) => <option key={company.id} value={company.id}>{company.code} — {company.name}</option>)}<option value="tenant">{t('iam.grants.tenantWide')}</option></select></Field>
      {companyId === null ? <p className="text-sm text-fg-muted">{t('iam.grants.tenantWarning')}</p> : null}
      <div className="grid gap-3 sm:grid-cols-2"><Field label={t('iam.grants.from')}><Input type="datetime-local" value={from} disabled={locked} onChange={(event) => { edit(); setFrom(event.target.value); }} /></Field>
        <Field label={t('iam.grants.to')}><Input type="datetime-local" value={to} disabled={locked} onChange={(event) => { edit(); setTo(event.target.value); }} /></Field></div>
      <p className="text-xs text-fg-muted">{t('iam.grants.dateHint')}</p>
      {!validDates ? <p role="alert" className="text-sm text-danger">{t('iam.grants.invalidDates')}</p> : null}
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(event) => { edit(); setReason(event.target.value); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}
    </div>
  </Dialog><ConfirmDialog open={discard} onCancel={() => setDiscard(false)} onConfirm={onClose} title={t('configuration.discardTitle')} description={t('configuration.discardDescription')} confirmLabel={t('common.confirm')} destructive /></>;
}

function GrantReview({ grant, action, onClose, onSaved }: { grant: IamGrant; action: 'approve' | 'revoke'; onClose: () => void; onSaved: () => void }) {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const [discard, setDiscard] = useState(false);
  const mutation = useMutation({ mutationFn: () => reviewGrant(tenantBasePath(scope.tenantId), grant, action, reason.trim(), key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(Boolean(reason.trim()), locked);
  const close = () => { if (locked) return; if (reason.trim()) setDiscard(true); else onClose(); };
  const stale = !grant.display || grant.display.currentRolePolicyVersion !== grant.rolePolicyVersion;
  return <><Dialog open onOpenChange={(open) => { if (!open) close(); }} title={t(`iam.grants.${action}`)} description={t(`iam.grants.${action}Hint`)}
    footer={<><Button disabled={locked} onClick={close}>{t('common.cancel')}</Button><Button variant={action === 'revoke' ? 'danger' : 'primary'} pending={mutation.isPending} disabled={!reason.trim() || (action === 'approve' && stale)} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'common.confirm')}</Button></>}>
    <div className="space-y-3"><TenantScopeLabel /><p className="font-medium">{grant.display?.memberName ?? grant.membershipId} · {grant.display?.roleName ?? grant.roleId}</p><p className="break-all text-xs text-fg-muted">{t('iam.members.userId')}: {grant.userId} · {t('iam.members.membershipId')}: {grant.membershipId}</p>
      <p className="text-sm">{t('iam.grants.scope')}: {grant.companyId ? `${grant.display?.companyCode ?? grant.companyId} — ${grant.display?.companyName ?? ''}` : t('iam.grants.tenantWide')}</p>
      <p className="text-sm">{t('iam.policyVersion')} {grant.rolePolicyVersion} · {t('iam.grants.version')} {grant.version}</p>
      <p className="text-sm">{formatDate(grant.effectiveFrom, { locale: i18n.language, withTime: true })} – {grant.effectiveTo ? formatDate(grant.effectiveTo, { locale: i18n.language, withTime: true }) : t('iam.members.openEnded')}</p>
      <p className="text-sm text-fg-muted">{t('iam.grants.proposalReason')}: {grant.reason}</p>
      {action === 'approve' && stale ? <p role="alert" className="text-sm text-danger">{t('iam.grants.staleRole')}</p> : null}
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(event) => { setReason(event.target.value); key.rotate(); mutation.reset(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog><ConfirmDialog open={discard} onCancel={() => setDiscard(false)} onConfirm={onClose} title={t('configuration.discardTitle')} description={t('configuration.discardDescription')} confirmLabel={t('common.confirm')} destructive /></>;
}
