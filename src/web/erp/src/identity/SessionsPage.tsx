import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';
import { tenantBasePath } from '@erp/api-client';
import { Button, ConfirmDialog, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, Notice, formatDate } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';
import { useDirtyGuard } from '../context/DirtyGuard';
import { useIdempotencyKey } from '../api/idempotency';
import { readCsrfToken } from '../api/csrf';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { browserSessions, revokeBrowserSession, type IamBrowserSession } from './api';
import { IamMutationError, TenantScopeLabel } from './IdentityShared';
import { AuthPolicyPanel } from './AuthPolicyPanel';

/** IAM-01: binding/session IDs are tenant-scoped management IDs, never cookies or tokens. */
export function SessionsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const client = useQueryClient();
  const [params, setParams] = useSearchParams();
  const canViewPolicy = scope.can('iam.session.view') || scope.can('iam.auth_policy.configure');
  const view = params.get('view') === 'policy' && canViewPolicy ? 'policy' : params.get('view') === 'all' && scope.can('iam.session.view') ? 'all' : 'mine';
  const all = view === 'all';
  const rawAfter = params.get('afterId');
  const after = rawAfter && /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(rawAfter) ? rawAfter : undefined;
  const [review, setReview] = useState<IamBrowserSession | null>(null);
  const [logoutConfirm, setLogoutConfirm] = useState(false);
  const [logoutError, setLogoutError] = useState(false);
  const logoutForm = useRef<HTMLFormElement>(null);
  const query = useQuery({ queryKey: scope.key('iam', 'sessions', all, after), queryFn: ({ signal }) => browserSessions(tenantBasePath(scope.tenantId), !all, after, signal), enabled: view !== 'policy' });
  const setView = (next: 'mine' | 'all' | 'policy') => setParams(next === 'mine' ? {} : { view: next });
  const setPage = (cursor?: string) => setParams(all ? cursor ? { view: 'all', afterId: cursor } : { view: 'all' } : cursor ? { afterId: cursor } : {});
  const stepUpUrl = `/bff/step-up?returnUrl=${encodeURIComponent(window.location.pathname + window.location.search)}`;
  const logout = () => {
    let token: string | null;
    try { token = readCsrfToken(); } catch { setLogoutError(true); return; }
    const input = logoutForm.current?.elements.namedItem('__RequestVerificationToken');
    if (!token || !(input instanceof HTMLInputElement)) { setLogoutError(true); return; }
    input.value = token;
    logoutForm.current?.requestSubmit();
  };
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <form ref={logoutForm} method="post" action="/bff/logout" className="hidden"><input type="hidden" name="__RequestVerificationToken" /></form>
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('iam.sessions.title')}</h1><p className="mt-1 text-sm text-fg-muted">{t('iam.sessions.description')}</p></div>
      <a href={stepUpUrl} className="inline-flex min-h-11 items-center rounded-control border border-line px-4 text-sm font-medium hover:bg-muted">{t('iam.sessions.stepUp')}</a>
    </div>
    <TenantScopeLabel />
    <div role="group" aria-label={t('iam.sessions.listScope')} className="flex flex-wrap gap-2">
      <Button variant={view === 'mine' ? 'primary' : 'secondary'} aria-pressed={view === 'mine'} onClick={() => setView('mine')}>{t('iam.sessions.mine')}</Button>
      {scope.can('iam.session.view') ? <Button variant={view === 'all' ? 'primary' : 'secondary'} aria-pressed={view === 'all'} onClick={() => setView('all')}>{t('iam.sessions.all')}</Button> : null}
      {canViewPolicy ? <Button variant={view === 'policy' ? 'primary' : 'secondary'} aria-pressed={view === 'policy'} onClick={() => setView('policy')}>{t('iam.sessions.tabPolicy')}</Button> : null}
    </div>
    {view === 'policy' ? <AuthPolicyPanel /> : <>
      <Notice tone="info" title={t('iam.sessions.tenantOnlyTitle')}>{t('iam.sessions.tenantOnly')}</Notice>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((item) => <article key={item.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div className="min-w-0 space-y-1"><h2 className="font-medium">{all ? item.displayName : t('iam.sessions.mySession')}{item.current ? <span className="ml-2 rounded-control bg-accent-soft px-2 py-1 text-xs text-accent">{t('iam.sessions.current')}</span> : null}</h2>
          {all ? <p className="break-all text-xs text-fg-muted">{t('iam.members.userId')}: {item.userId}</p> : null}
          <p className="text-sm">{t('iam.sessions.state')}: {t(`iam.sessions.states.${item.state}`)}</p>
          <p className="text-xs text-fg-muted">{t('iam.sessions.issued')}: {formatDate(item.createdAt, { locale: i18n.language, withTime: true })} · {t('iam.sessions.lastSeen')}: {formatDate(item.lastSeenAt, { locale: i18n.language, withTime: true })}</p>
          <p className="text-xs text-fg-muted">{t('iam.sessions.idleExpiry')}: {formatDate(item.idleExpiresAt, { locale: i18n.language, withTime: true })} · {t('iam.sessions.absoluteExpiry')}: {formatDate(item.absoluteExpiresAt, { locale: i18n.language, withTime: true })}</p>
          {item.current ? <p className="text-sm text-fg-muted">{t('iam.sessions.currentLogoutHint')}</p> : null}
          {item.revokedAt ? <p className="text-xs text-fg-muted">{t('iam.sessions.revokedAt')}: {formatDate(item.revokedAt, { locale: i18n.language, withTime: true })}{item.revokedReason ? ` · ${item.revokedReason}` : ''}</p> : null}
        </div>{item.state === 'active' && item.current ? <Button variant="danger" onClick={() => { setLogoutError(false); setLogoutConfirm(true); }}>{t('iam.sessions.signOut')}</Button>
          : item.state === 'active' && (item.userId === session.user.id || (scope.can('iam.session.view') && scope.can('iam.session.revoke')))
            ? <Button variant="danger" onClick={() => setReview(item)}>{t('iam.sessions.revoke')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('iam.sessions.empty')} />}
    {query.data ? <div className="flex gap-2">{after ? <Button onClick={() => setPage()}>{t('iam.firstPage')}</Button> : null}{query.data.nextCursor ? <Button onClick={() => setPage(query.data.nextCursor!)}>{t('iam.nextPage')}</Button> : null}</div> : null}
    </>}
    {review ? <SessionReview key={review.id} current={review} onClose={() => setReview(null)} onSaved={() => {
      setReview(null);
      void client.invalidateQueries({ queryKey: scope.key('iam', 'sessions') });
    }} /> : null}
    <ConfirmDialog open={logoutConfirm} onCancel={() => setLogoutConfirm(false)} onConfirm={logout} title={t('iam.sessions.signOut')}
      description={<>{t('iam.sessions.signOutHint')}{logoutError ? <span role="alert" className="mt-2 block text-sm text-danger">{t('iam.sessions.logoutUnavailable')}</span> : null}</>}
      confirmLabel={t('iam.sessions.signOut')} destructive />
  </section>;
}

function SessionReview({ current, onClose, onSaved }: { current: IamBrowserSession; onClose: () => void; onSaved: () => void }) {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const [discard, setDiscard] = useState(false);
  const mutation = useMutation({ mutationFn: () => revokeBrowserSession(tenantBasePath(scope.tenantId), current, reason.trim(), key.get()), retry: false, onSuccess: onSaved });
  const uncertain = isUncertainMutationOutcome(mutation.error);
  const locked = mutation.isPending || uncertain;
  useDirtyGuard(Boolean(reason.trim()), locked);
  const close = () => { if (locked) return; if (reason.trim()) setDiscard(true); else onClose(); };
  return <><Dialog open onOpenChange={(open) => { if (!open) close(); }} title={t('iam.sessions.revoke')} description={t('iam.sessions.revokeHint')}
    footer={<><Button disabled={locked} onClick={close}>{t('common.cancel')}</Button><Button variant="danger" pending={mutation.isPending} disabled={!reason.trim() || mutation.isPending} onClick={() => mutation.mutate()}>{t(uncertain ? 'iam.retry' : 'common.confirm')}</Button></>}>
    <div className="space-y-4"><TenantScopeLabel /><p className="font-medium">{current.displayName}</p>
      <p className="break-all text-xs text-fg-muted">{t('iam.members.userId')}: {current.userId} · {t('iam.sessions.sessionId')}: {current.id}</p>
      <p className="text-sm text-fg-muted">{t('iam.sessions.issued')}: {formatDate(current.createdAt, { locale: i18n.language, withTime: true })} · {t('iam.sessions.lastSeen')}: {formatDate(current.lastSeenAt, { locale: i18n.language, withTime: true })}</p>
      <p className="text-sm text-fg-muted">{t('iam.sessions.version')}: {current.version}</p>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(event) => { setReason(event.target.value); key.rotate(); mutation.reset(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}
    </div>
  </Dialog><ConfirmDialog open={discard} onCancel={() => setDiscard(false)} onConfirm={onClose} title={t('configuration.discardTitle')} description={t('configuration.discardDescription')} confirmLabel={t('common.confirm')} destructive /></>;
}
