import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState, formatDate } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError, TenantScopeLabel } from '../identity/IdentityShared';
import { createSodException, listSodExceptions, reviewSodException, type SodExceptionRecord } from './api';

export function SodExceptionsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const [open, setOpen] = useState(false);
  const [review, setReview] = useState<{ rec: SodExceptionRecord; action: 'approve' | 'revoke' } | null>(null);
  const query = useQuery({ queryKey: scope.key('gov', 'sod-exceptions'), queryFn: ({ signal }) => listSodExceptions(base, undefined, signal), enabled: scope.can('grc.sod_exception.view') });
  const refresh = () => { void client.invalidateQueries({ queryKey: scope.key('gov', 'sod-exceptions') }); };
  if (!scope.can('grc.sod_exception.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('governance.excTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('governance.excDesc')}</p></div>
      {scope.can('grc.sod_exception.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('governance.createExc')}</Button> : null}
    </div>
    <TenantScopeLabel />
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((item) => <article key={item.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div className="space-y-1"><h2 className="font-medium">{item.ruleId} · {item.memberName} ({item.status})</h2>
          <p className="text-xs text-fg-muted">{t('iam.invitations.expiresAt')}: {formatDate(item.expiresAt, { locale: i18n.language, withTime: true })} · {item.compensatingControl}</p>
          <p className="text-xs text-fg-muted">{t('iam.reason')}: {item.reason}</p></div>
        <div className="flex gap-2">
          {item.status === 'pending_approval' && item.requestedBy !== session.user.id && item.memberUserId !== session.user.id && scope.can('grc.sod_exception.approve') ? <Button variant="primary" onClick={() => setReview({ rec: item, action: 'approve' })}>{t('governance.approveExc')}</Button> : null}
          {(item.status === 'pending_approval' || item.status === 'approved') && scope.can('grc.sod_exception.approve') ? <Button variant="danger" onClick={() => setReview({ rec: item, action: 'revoke' })}>{t('governance.revokeExc')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('governance.noExceptions')} />}
    {open ? <CreateExceptionDialog onClose={() => setOpen(false)} onSaved={() => { setOpen(false); refresh(); }} /> : null}
    {review ? <ReviewExceptionDialog {...review} onClose={() => setReview(null)} onSaved={() => { setReview(null); refresh(); }} /> : null}
  </section>;
}

function CreateExceptionDialog({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [ruleId, setRuleId] = useState('SOD-02');
  const [membershipId, setMembershipId] = useState('');
  const [days, setDays] = useState('30');
  const [cc, setCc] = useState('');
  const [reason, setReason] = useState('');
  const mutation = useMutation({
    mutationFn: () => createSodException(tenantBasePath(scope.tenantId), { ruleId, membershipId: membershipId.trim(), companyId: scope.companyId, compensatingControl: cc.trim(), reason: reason.trim(), effectiveFrom: null, durationDays: Number.parseInt(days, 10) }, key.get()),
    retry: false, onSuccess: onSaved,
  });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('governance.createExc')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!membershipId.trim() || !cc.trim() || !reason.trim()} onClick={() => mutation.mutate()}>{t('common.save')}</Button></>}>
    <div className="space-y-3"><TenantScopeLabel />
      <Field label="Rule (CB only)" required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={ruleId} disabled={locked} onChange={(e) => setRuleId(e.target.value)}>
        <option value="SOD-02">SOD-02</option><option value="SOD-11">SOD-11</option><option value="SOD-14">SOD-14</option><option value="SOD-16">SOD-16</option></select></Field>
      <Field label={t('iam.members.membershipId')} required><Input value={membershipId} disabled={locked} onChange={(e) => { setMembershipId(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('governance.durationDays')} required><Input type="number" min={1} max={90} value={days} disabled={locked} onChange={(e) => setDays(e.target.value)} /></Field>
      <Field label={t('governance.compensatingControl')} required><Input value={cc} maxLength={500} disabled={locked} onChange={(e) => { setCc(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}

function ReviewExceptionDialog({ rec, action, onClose, onSaved }: { rec: SodExceptionRecord; action: 'approve' | 'revoke'; onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const mutation = useMutation({ mutationFn: () => reviewSodException(tenantBasePath(scope.tenantId), rec, action, reason.trim(), key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t(action === 'approve' ? 'governance.approveExc' : 'governance.revokeExc')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant={action === 'revoke' ? 'danger' : 'primary'} pending={mutation.isPending} disabled={!reason.trim()} onClick={() => mutation.mutate()}>{t('common.confirm')}</Button></>}>
    <div className="space-y-3"><p className="text-sm">{rec.ruleId} · {rec.memberName}</p>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}
