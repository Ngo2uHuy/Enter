import { useMutation } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, ConfirmDialog, Dialog, Field, Input } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useDirtyGuard } from '../context/DirtyGuard';
import { useIdempotencyKey } from '../api/idempotency';
import { isUncertainMutationOutcome } from '../api/problem';
import { revokeInvitation, type CreatedInvitation, type IamInvitation } from './api';
import { IamMutationError, TenantScopeLabel } from './IdentityShared';

export function OneTimeLinkDialog({ created, onClose }: { created: CreatedInvitation; onClose: () => void }) {
  const { t } = useTranslation();
  const [copied, setCopied] = useState(false);
  const fullUrl = created.acceptPath ? `${window.location.origin}${created.acceptPath}` : '';
  const copy = () => { if (!fullUrl || !navigator.clipboard) return; void navigator.clipboard.writeText(fullUrl).then(() => setCopied(true)); };
  return <Dialog open onOpenChange={(open) => { if (!open) onClose(); }} title={t('iam.invitations.linkTitle')} description={t('iam.invitations.linkWarning')}
    footer={<><Button onClick={copy}>{t(copied ? 'iam.invitations.copied' : 'iam.invitations.copyLink')}</Button><Button variant="primary" onClick={onClose}>{t('common.confirm')}</Button></>}>
    <div className="space-y-3"><p className="text-sm font-medium">{created.invitation.recipientEmail}</p>
      <p className="break-all rounded-control border border-line bg-muted p-3 font-mono text-xs">{fullUrl}</p>
      {created.invitation.initialRequiresApproval ? <p className="text-xs text-fg-muted">{t('iam.invitations.sensitiveNotice')}</p> : null}</div>
  </Dialog>;
}

export function RevokeInvitationDialog({ invitation, onClose, onSaved }: { invitation: IamInvitation; onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const [discard, setDiscard] = useState(false);
  const mutation = useMutation({ mutationFn: () => revokeInvitation(tenantBasePath(scope.tenantId), invitation, reason.trim(), key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(Boolean(reason.trim()), locked);
  const close = () => { if (locked) return; if (reason.trim()) setDiscard(true); else onClose(); };
  return <><Dialog open onOpenChange={(open) => { if (!open) close(); }} title={t('iam.invitations.revoke')} description={t('iam.invitations.revokeHint')}
    footer={<><Button disabled={locked} onClick={close}>{t('common.cancel')}</Button><Button variant="danger" pending={mutation.isPending} disabled={!reason.trim()} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'common.confirm')}</Button></>}>
    <div className="space-y-4"><TenantScopeLabel /><p className="font-medium">{invitation.recipientEmail}</p>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { setReason(e.target.value); key.rotate(); mutation.reset(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog><ConfirmDialog open={discard} onCancel={() => setDiscard(false)} onConfirm={onClose} title={t('configuration.discardTitle')} description={t('configuration.discardDescription')} confirmLabel={t('common.confirm')} destructive /></>;
}
