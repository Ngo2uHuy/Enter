import { useMutation, useQuery, useQueryClient, type UseQueryResult } from '@tanstack/react-query';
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
import { changeMemberState, members, type CreatedInvitation, type IamInvitation, type IamMember } from './api';
import { IamMutationError, TenantScopeLabel } from './IdentityShared';
import { InviteMemberDialog } from './InviteMemberDialog';
import { InvitationListPanel } from './InvitationListPanel';
import { OneTimeLinkDialog, RevokeInvitationDialog } from './InvitationDialogs';

const UUID_RE = /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i;

/** IAM-02: tenant membership reduction, invitations and clean recovery. */
export function MembersPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const client = useQueryClient();
  const [searchParams, setSearchParams] = useSearchParams();
  const tab = searchParams.get('tab') === 'invitations' ? 'invitations' : 'members';
  const requestedCursor = searchParams.get('afterId');
  const after = requestedCursor && UUID_RE.test(requestedCursor) ? requestedCursor : undefined;
  const [review, setReview] = useState<{ member: IamMember; action: 'lock' | 'end' } | null>(null);
  const [inviteState, setInviteState] = useState<{ open: boolean; target?: IamMember }>({ open: false });
  const [createdLink, setCreatedLink] = useState<CreatedInvitation | null>(null);
  const [revokeTarget, setRevokeTarget] = useState<IamInvitation | null>(null);
  const query = useQuery({ queryKey: scope.key('iam', 'members', after), queryFn: ({ signal }) => members(tenantBasePath(scope.tenantId), after, signal), enabled: scope.can('iam.user.view') && tab === 'members' });
  const refresh = () => { void client.invalidateQueries({ queryKey: scope.key('iam') }); void client.invalidateQueries({ queryKey: companyKeyPrefix(scope.tenantId, scope.companyId) }); };
  if (!scope.can('iam.user.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('iam.members.title')}</h1><p className="mt-1 text-sm text-fg-muted">{t('iam.members.description')}</p></div>
      {scope.can('iam.user.invite') ? <Button variant="primary" onClick={() => setInviteState({ open: true })}>{t('iam.invitations.invite')}</Button> : null}
    </div>
    <TenantScopeLabel />
    <div role="tablist" aria-label={t('iam.members.title')} className="flex gap-2 border-b border-line pb-2">
      {(['members', 'invitations'] as const).map((item) => <button key={item} type="button" role="tab" aria-selected={tab === item}
        className={cn('min-h-11 rounded-control px-4 text-sm font-medium', tab === item ? 'bg-accent-soft text-accent' : 'text-fg-muted hover:bg-muted')}
        onClick={() => setSearchParams(item === 'invitations' ? { tab: 'invitations' } : {})}>{t(item === 'members' ? 'iam.members.tabMembers' : 'iam.members.tabInvitations')}</button>)}
    </div>
    {tab === 'invitations' ? <InvitationListPanel after={after} onPage={(next) => setSearchParams(next ? { tab: 'invitations', afterId: next } : { tab: 'invitations' })} onRevoke={setRevokeTarget} />
      : <MemberList query={query} after={after} userId={session.user.id} canSuspend={scope.can('iam.user.suspend')} canEnd={scope.can('iam.membership.end')} canInvite={scope.can('iam.user.invite')}
          onAction={setReview} onRecover={(member) => setInviteState({ open: true, target: member })} onPage={(next) => setSearchParams(next ? { afterId: next } : {})} locale={i18n.language} />}
    {review ? <MemberReview key={`${review.member.id}/${review.action}`} {...review} onClose={() => setReview(null)} onSaved={() => { setReview(null); refresh(); }} /> : null}
    {inviteState.open ? <InviteMemberDialog key={inviteState.target?.id ?? 'new'} target={inviteState.target} onClose={() => setInviteState({ open: false })} onCreated={(res) => { setInviteState({ open: false }); refresh(); if (res.acceptPath) setCreatedLink(res); }} /> : null}
    {createdLink ? <OneTimeLinkDialog created={createdLink} onClose={() => setCreatedLink(null)} /> : null}
    {revokeTarget ? <RevokeInvitationDialog invitation={revokeTarget} onClose={() => setRevokeTarget(null)} onSaved={() => { setRevokeTarget(null); refresh(); }} /> : null}
  </section>;
}

function MemberList({ query, after, userId, canSuspend, canEnd, canInvite, onAction, onRecover, onPage, locale }: {
  query: UseQueryResult<{ items: IamMember[]; nextCursor: string | null }>; after: string | undefined; userId: string;
  canSuspend: boolean; canEnd: boolean; canInvite: boolean;
  onAction: (v: { member: IamMember; action: 'lock' | 'end' }) => void; onRecover: (m: IamMember) => void;
  onPage: (next: string | undefined) => void; locale: string;
}) {
  const { t } = useTranslation();
  if (query.isPending) return <LoadingState />;
  if (query.isError) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  return <>
    {query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((member) => <article key={member.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
      <div className="min-w-0"><h2 className="font-medium">{member.displayName}</h2><p className="break-all text-xs text-fg-muted">{member.userId}</p>
        <p className="mt-1 text-sm">{t('iam.members.membershipState')}: {t(`iam.members.states.${member.state}`, { defaultValue: member.state })} · {t('iam.members.userState')}: {t(`iam.members.states.${member.userState}`, { defaultValue: member.userState })}</p>
        <p className="text-xs text-fg-muted">{t('iam.members.effective')}: {formatDate(member.effectiveFrom, { locale, withTime: true })} – {member.effectiveTo ? formatDate(member.effectiveTo, { locale, withTime: true }) : t('iam.members.openEnded')}</p></div>
      {member.userId !== userId ? <div className="flex flex-wrap gap-2">
        {member.state === 'active' && canSuspend ? <Button onClick={() => onAction({ member, action: 'lock' })}>{t('iam.members.lock')}</Button> : null}
        {['active', 'invited', 'locked'].includes(member.state) && canEnd ? <Button variant="danger" onClick={() => onAction({ member, action: 'end' })}>{t('iam.members.end')}</Button> : null}
        {['locked', 'ended'].includes(member.state) && member.userState === 'active' && canInvite ? <Button onClick={() => onRecover(member)}>{t('iam.members.recover')}</Button> : null}
      </div> : null}
    </article>)}</div> : <EmptyState title={t('iam.members.empty')} />}
    <div className="flex gap-2">{after ? <Button onClick={() => onPage(undefined)}>{t('iam.firstPage')}</Button> : null}{query.data.nextCursor ? <Button onClick={() => onPage(query.data.nextCursor ?? undefined)}>{t('iam.nextPage')}</Button> : null}</div>
  </>;
}

function MemberReview({ member, action, onClose, onSaved }: { member: IamMember; action: 'lock' | 'end'; onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const [discard, setDiscard] = useState(false);
  const mutation = useMutation({ mutationFn: () => changeMemberState(tenantBasePath(scope.tenantId), member, action, reason.trim(), key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(Boolean(reason.trim()), locked);
  const close = () => { if (locked) return; if (reason.trim()) setDiscard(true); else onClose(); };
  return <><Dialog open onOpenChange={(open) => { if (!open) close(); }} title={t(`iam.members.${action}`)} description={t(`iam.members.${action}Hint`)}
    footer={<><Button disabled={locked} onClick={close}>{t('common.cancel')}</Button><Button variant="danger" pending={mutation.isPending} disabled={!reason.trim()} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'common.confirm')}</Button></>}>
    <div className="space-y-4"><TenantScopeLabel /><p className="font-medium">{member.displayName}</p><p className="break-all text-xs text-fg-muted">{t('iam.members.userId')}: {member.userId} · {t('iam.members.membershipId')}: {member.id}</p><p className="text-sm text-fg-muted">{t('iam.members.membershipState')}: {t(`iam.members.states.${member.state}`, { defaultValue: member.state })} · {t('iam.members.userState')}: {t(`iam.members.states.${member.userState}`, { defaultValue: member.userState })}</p>
      <p className="text-sm text-fg-muted">{t('iam.members.version')}: {member.version}</p>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(event) => { setReason(event.target.value); key.rotate(); mutation.reset(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog><ConfirmDialog open={discard} onCancel={() => setDiscard(false)} onConfirm={onClose} title={t('configuration.discardTitle')} description={t('configuration.discardDescription')} confirmLabel={t('common.confirm')} destructive /></>;
}
