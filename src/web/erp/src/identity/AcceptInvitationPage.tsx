import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useSearchParams } from 'react-router-dom';
import { Button, ErrorState, Field, Input, formatDate } from '@erp/design-system';
import { isApiError } from '../api/problem';
import { useSession } from '../session/SessionProvider';
import { acceptInvitation, previewInvitation, type AcceptedInvitation, type InvitationPreview } from './api';
import { IamMutationError } from './IdentityShared';

/** IAM-02: authenticated user verifies and accepts a one-time invitation without prior tenant membership. */
export function AcceptInvitationPage() {
  const { t, i18n } = useTranslation();
  const session = useSession();
  const client = useQueryClient();
  const [searchParams] = useSearchParams();
  const [token, setToken] = useState(() => (searchParams.get('token') ?? '').trim());
  const [preview, setPreview] = useState<InvitationPreview | null>(null);
  const [accepted, setAccepted] = useState<AcceptedInvitation | null>(null);

  const previewMutation = useMutation({
    mutationFn: (value: string) => previewInvitation(value),
    retry: false,
    onSuccess: (data) => setPreview(data),
  });
  const acceptMutation = useMutation({
    mutationFn: (value: string) => acceptInvitation(value),
    retry: false,
    onSuccess: (data) => {
      setAccepted(data);
      void client.invalidateQueries({ queryKey: ['session'] });
    },
  });

  useEffect(() => {
    const initial = searchParams.get('token')?.trim();
    if (!initial) return;
    window.history.replaceState({}, document.title, window.location.pathname);
    previewMutation.mutate(initial);
    // Only run once for the initial query token to strip it from browser history immediately.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  if (accepted) {
    const grantKey = accepted.initialGrantNote ? `iam.invitations.grantNotes.${accepted.initialGrantNote}` : null;
    return <main className="mx-auto max-w-xl space-y-5 p-6">
      <div className="space-y-3 rounded-surface border border-line bg-surface p-6">
        <h1 className="text-2xl font-semibold tracking-tight">{t('iam.invitations.acceptedTitle')}</h1>
        <p className="text-sm text-fg-muted">{t('iam.invitations.acceptedHint', { name: accepted.tenantName })}</p>
        {accepted.recovered ? <p className="text-sm text-fg-muted">{t('iam.invitations.recoveryBadge')}</p> : null}
        {grantKey ? <p className="text-sm">{t(grantKey, { defaultValue: accepted.initialGrantNote ?? '' })}</p> : null}
        <div className="pt-2"><Link to="/" className="inline-flex min-h-11 items-center rounded-control bg-accent px-4 py-2 text-sm font-medium text-accent-fg">{t('iam.invitations.goToWorkspace')}</Link></div>
      </div>
    </main>;
  }

  return <main className="mx-auto max-w-xl space-y-5 p-6">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('iam.invitations.acceptTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('iam.invitations.acceptDescription')}</p></div>
    <div className="space-y-4 rounded-surface border border-line bg-surface p-6">
      <p className="text-sm text-fg-muted">{session.user.displayName} · {session.user.id}</p>
      <Field label={t('iam.invitations.tokenLabel')} required>
        <Input value={token} maxLength={64} disabled={previewMutation.isPending || acceptMutation.isPending} onChange={(e) => { setToken(e.target.value); setPreview(null); previewMutation.reset(); acceptMutation.reset(); }} />
      </Field>
      <Button disabled={!token.trim() || previewMutation.isPending || acceptMutation.isPending} pending={previewMutation.isPending} onClick={() => previewMutation.mutate(token.trim())}>{t('iam.invitations.checkToken')}</Button>
      {previewMutation.isError ? <ErrorState problem={isApiError(previewMutation.error) ? previewMutation.error.toProblem() : null} onRetry={() => previewMutation.mutate(token.trim())} /> : null}
      {preview ? <div className="space-y-2 rounded-control border border-line bg-muted/40 p-4 text-sm">
        <p className="font-medium">{t('iam.invitations.organization')}: {preview.tenantName}</p>
        <p>{t('iam.invitations.email')}: {preview.recipientEmail}</p>
        <p>{t('iam.sessions.state')}: {t(`iam.invitations.states.${preview.status}`, { defaultValue: preview.status })}</p>
        <p className="text-xs text-fg-muted">{t('iam.invitations.expiresAt')}: {formatDate(preview.expiresAt, { locale: i18n.language, withTime: true })}</p>
        {preview.recovery ? <p className="text-xs text-fg-muted">{t('iam.invitations.recoveryBadge')}</p> : null}
        {preview.initialRoleCode ? <p>{t('iam.grants.role')}: {preview.initialRoleCode} — {preview.initialRoleName}{preview.initialCompanyCode ? ` (${preview.initialCompanyCode})` : ` (${t('iam.grants.tenantWide')})`}</p> : null}
        {preview.initialRequiresApproval ? <p className="text-xs text-fg-muted">{t('iam.invitations.sensitiveNotice')}</p> : null}
        {preview.status === 'pending' ? <div className="pt-2"><Button variant="primary" pending={acceptMutation.isPending} onClick={() => acceptMutation.mutate(token.trim())}>{t('iam.invitations.acceptAction')}</Button></div> : null}
      </div> : null}
      {acceptMutation.isError ? <IamMutationError error={acceptMutation.error} /> : null}
    </div>
  </main>;
}
