import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState, formatDate, formatMoney } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { decideApprovalRequest, listApprovalRequests, type ApprovalInstanceDto } from './api';
import { useSession } from '../session/SessionProvider';

/** UX-04 (/approvals/inbox): hộp phê duyệt hiển thị snapshot/version/checksum/gross VND; duyệt/từ chối kiểm If-Match & SoD. */
export function ApprovalInboxPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const session = useSession();
  const [stateFilter, setStateFilter] = useState<'pending' | 'approved' | 'rejected'>('pending');
  const [reasons, setReasons] = useState<Record<string, string>>({});
  const q = useQuery({ queryKey: scope.key('wfl', 'inbox', stateFilter), queryFn: ({ signal }) => listApprovalRequests(base, signal, stateFilter), enabled: scope.can('wfl.request.view') });

  const decideMut = useMutation({
    mutationFn: ({ item, action, reason }: { item: ApprovalInstanceDto; action: 'approve' | 'reject'; reason: string }) =>
      decideApprovalRequest(base, item, action, reason, key.get()),
    retry: false,
    onSuccess: (_result, variables) => { key.rotate(); setReasons((current) => ({ ...current, [variables.item.id]: '' })); void client.invalidateQueries({ queryKey: scope.key('wfl', 'inbox') }); },
    onError: (error) => { if (!isUncertainMutationOutcome(error)) key.rotate(); },
  });
  const uncertain = isUncertainMutationOutcome(decideMut.error);
  const stepUpUrl = `/bff/step-up?returnUrl=${encodeURIComponent(window.location.pathname + window.location.search)}`;

  if (!scope.can('wfl.request.view')) return <PermissionDeniedState />;

  return (
    <DocumentFrame title={t('ux.inboxTitle')} status="pending_approval" subtitle={t('ux.inboxDesc')}>
      <div className="mb-4 max-w-xs">
        <Field label={t('ux.inboxFilter')}>
          <select className="w-full rounded-control border border-line bg-surface p-2 text-sm" value={stateFilter} onChange={(e) => setStateFilter(e.target.value as 'pending' | 'approved' | 'rejected')}>
            <option value="pending">{t('ux.inboxPending')}</option>
            <option value="approved">{t('ux.inboxApproved')}</option>
            <option value="rejected">{t('ux.inboxRejected')}</option>
          </select>
        </Field>
      </div>
      {decideMut.error ? <IamMutationError error={decideMut.error} /> : null}
      {uncertain && decideMut.variables ? <Button onClick={() => decideMut.mutate(decideMut.variables!)} pending={decideMut.isPending}>{t('ux.retrySameDecision')}</Button> : null}
      {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
        : q.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{q.data.items.map((x) => (
          <article key={x.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
            <div>
              <h2 className="font-medium">{x.documentType} · {x.documentId.slice(0, 8)} v{x.documentVersion} ({x.state})</h2>
              <p className="text-xs text-fg-muted">{formatMoney(x.grossAmount, x.currencyCode, { locale: i18n.language })} ({formatMoney(x.grossAmountVnd, 'VND', { locale: i18n.language })}) · L{x.currentLevel}/{x.requiredLevels} · {x.documentChecksum.slice(0, 12)}</p>
              <details className="mt-2 text-sm"><summary>{t('ux.approvalSnapshot')}</summary>
                <p>{t('ux.submittedAt')}: {formatDate(x.submittedAt, { locale: i18n.language, withTime: true })}</p><p>{t('ux.decisionReason')}: {x.reason ?? '—'}</p>
                <p className="break-all">{t('ux.snapshotChecksum')}: {x.documentChecksum}</p>
                <ol>{x.steps.map((step) => <li key={step.id}>{step.levelNo}. {step.requiredRoleCode} · {step.state} · {step.decisionReason} {step.decidedAt}</li>)}</ol>
              </details>
              {x.requiredLevels > 1 ? <a className="inline-flex min-h-11 items-center underline" href={stepUpUrl}>{t('iam.sessions.stepUp')}</a> : null}
              <Input maxLength={500} disabled={decideMut.isPending || uncertain} aria-label={`${t('ux.decisionReason')} ${x.documentId}`} placeholder={t('ux.decisionReason')} value={reasons[x.id] ?? ''} onChange={(e) => setReasons((current) => ({ ...current, [x.id]: e.target.value }))} />
            </div>
            <div className="flex gap-2">
              {scope.can('wfl.request.approve') ? <Button pending={decideMut.isPending} disabled={uncertain || x.submittedBy === session.user.id || x.steps.some((s) => s.actorUserId === session.user.id && s.state === 'approved')} onClick={() => decideMut.mutate({ item: x, action: 'approve', reason: (reasons[x.id] ?? '').trim() })}>{t('finance.approveAction')}</Button> : null}
              {scope.can('wfl.request.reject') ? <Button variant="secondary" pending={decideMut.isPending} disabled={uncertain || !reasons[x.id]?.trim() || x.submittedBy === session.user.id} onClick={() => decideMut.mutate({ item: x, action: 'reject', reason: (reasons[x.id] ?? '').trim() })}>{t('ux.rejectAction')}</Button> : null}
            </div>
          </article>
        ))}</div> : <EmptyState title={t('ux.inboxEmpty')} />}
    </DocumentFrame>
  );
}
