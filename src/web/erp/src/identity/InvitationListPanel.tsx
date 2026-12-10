import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, EmptyState, ErrorState, LoadingState, formatDate } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { invitations, type IamInvitation } from './api';

export function InvitationListPanel({ after, onPage, onRevoke }: {
  after: string | undefined; onPage: (next: string | undefined) => void; onRevoke: (inv: IamInvitation) => void;
}) {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const query = useQuery({ queryKey: scope.key('iam', 'invitations', after), queryFn: ({ signal }) => invitations(tenantBasePath(scope.tenantId), after, signal) });
  if (query.isPending) return <LoadingState />;
  if (query.isError) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  return <>
    {query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((inv) => <article key={inv.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
      <div className="min-w-0 space-y-1">
        <h2 className="font-medium">{inv.recipientEmail}{inv.recipientDisplayName ? ` · ${inv.recipientDisplayName}` : ''}</h2>
        <p className="text-sm">{t('iam.sessions.state')}: {t(`iam.invitations.states.${inv.status}`, { defaultValue: inv.status })}{inv.display?.initialRoleCode ? ` · ${inv.display.initialRoleCode} (${inv.display.initialCompanyCode ?? t('iam.grants.tenantWide')})` : ''}</p>
        <p className="text-xs text-fg-muted">{t('iam.invitations.expiresAt')}: {formatDate(inv.expiresAt, { locale: i18n.language, withTime: true })} · {t('iam.invitations.invitedBy')}: {inv.display?.invitedByDisplayName ?? inv.invitedBy}</p>
        {inv.initialRequiresApproval ? <p className="text-xs text-fg-muted">{t('iam.invitations.sensitiveNotice')}</p> : null}
        <p className="text-xs text-fg-muted">{t('iam.reason')}: {inv.reason}</p>
      </div>
      {(inv.status === 'pending' || inv.status === 'expired') && scope.can('iam.user.invite') ? <Button variant="danger" onClick={() => onRevoke(inv)}>{t('iam.invitations.revoke')}</Button> : null}
    </article>)}</div> : <EmptyState title={t('iam.invitations.empty')} />}
    <div className="flex gap-2">{after ? <Button onClick={() => onPage(undefined)}>{t('iam.firstPage')}</Button> : null}{query.data.nextCursor ? <Button onClick={() => onPage(query.data.nextCursor ?? undefined)}>{t('iam.nextPage')}</Button> : null}</div>
  </>;
}
