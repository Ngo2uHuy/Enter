import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState, formatDate } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError, TenantScopeLabel } from '../identity/IdentityShared';
import { createSecret, listSecrets, revokeSecret, rotateSecret, type SecretReference } from './api';

export function SecretReferencesPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const [open, setOpen] = useState(false);
  const [action, setAction] = useState<{ item: SecretReference; kind: 'rotate' | 'revoke' } | null>(null);
  const query = useQuery({ queryKey: scope.key('cfg', 'secrets'), queryFn: ({ signal }) => listSecrets(base, signal), enabled: scope.can('cfg.secret.view_metadata') });
  const refresh = () => { void client.invalidateQueries({ queryKey: scope.key('cfg', 'secrets') }); };
  if (!scope.can('cfg.secret.view_metadata')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('configuration.secretsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('configuration.secretsDesc')}</p></div>
      {scope.can('cfg.secret.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('configuration.createSecret')}</Button> : null}
    </div>
    <TenantScopeLabel />
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((s) => <article key={s.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div className="min-w-0 space-y-1"><h2 className="font-medium">{s.code} — {s.name} ({s.state})</h2>
          <p className="break-all font-mono text-xs text-fg-muted">{s.provider} · {s.vaultUri} · v{s.keyVersion}</p>
          <p className="text-xs text-fg-muted">{t('configuration.owner')}: {s.ownerRole} · {formatDate(s.lastRotatedAt, { locale: i18n.language, withTime: true })}</p></div>
        {s.state === 'active' ? <div className="flex gap-2">
          {scope.can('cfg.secret.rotate') ? <Button onClick={() => setAction({ item: s, kind: 'rotate' })}>{t('configuration.rotateSecret')}</Button> : null}
          {scope.can('cfg.secret.revoke') ? <Button variant="danger" onClick={() => setAction({ item: s, kind: 'revoke' })}>{t('configuration.revokeSecret')}</Button> : null}
        </div> : null}
      </article>)}</div> : <EmptyState title={t('configuration.noSecrets')} />}
    {open ? <CreateSecretDialog onClose={() => setOpen(false)} onSaved={() => { setOpen(false); refresh(); }} /> : null}
    {action ? <SecretActionDialog {...action} onClose={() => setAction(null)} onSaved={() => { setAction(null); refresh(); }} /> : null}
  </section>;
}

function CreateSecretDialog({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [provider, setProvider] = useState('vault');
  const [vaultUri, setVaultUri] = useState('vault://erp/vn/');
  const [reason, setReason] = useState('');
  const mutation = useMutation({
    mutationFn: () => createSecret(tenantBasePath(scope.tenantId), { code: code.trim(), name: name.trim(), provider, vaultUri: vaultUri.trim(), ownerRole: 'ADM', rotationDays: 90, expiresAt: null, reason: reason.trim() }, key.get()),
    retry: false, onSuccess: onSaved,
  });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('configuration.createSecret')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!code.trim() || !name.trim() || !vaultUri.trim() || !reason.trim()} onClick={() => mutation.mutate()}>{t('common.save')}</Button></>}>
    <div className="space-y-3"><TenantScopeLabel />
      <Field label={t('foundation.code')} required><Input value={code} maxLength={64} disabled={locked} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.name')} required><Input value={name} maxLength={200} disabled={locked} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
      <Field label="Provider" required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={provider} disabled={locked} onChange={(e) => setProvider(e.target.value)}><option value="vault">vault</option><option value="kms">kms</option><option value="hsm">hsm</option><option value="env_ref">env_ref</option></select></Field>
      <Field label="Vault URI" required><Input value={vaultUri} maxLength={500} disabled={locked} onChange={(e) => { setVaultUri(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}

function SecretActionDialog({ item, kind, onClose, onSaved }: { item: SecretReference; kind: 'rotate' | 'revoke'; onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [vaultUri, setVaultUri] = useState(item.vaultUri);
  const [reason, setReason] = useState('');
  const mutation = useMutation({
    mutationFn: () => kind === 'rotate' ? rotateSecret(tenantBasePath(scope.tenantId), item, vaultUri.trim(), reason.trim(), key.get()) : revokeSecret(tenantBasePath(scope.tenantId), item, reason.trim(), key.get()),
    retry: false, onSuccess: onSaved,
  });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t(kind === 'rotate' ? 'configuration.rotateSecret' : 'configuration.revokeSecret')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant={kind === 'revoke' ? 'danger' : 'primary'} pending={mutation.isPending} disabled={!reason.trim()} onClick={() => mutation.mutate()}>{t('common.confirm')}</Button></>}>
    <div className="space-y-3"><p className="text-sm">{item.code} (v{item.keyVersion})</p>
      {kind === 'rotate' ? <Field label="Vault URI" required><Input value={vaultUri} maxLength={500} disabled={locked} onChange={(e) => { setVaultUri(e.target.value); key.rotate(); }} /></Field> : null}
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}
