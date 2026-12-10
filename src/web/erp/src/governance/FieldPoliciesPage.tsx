import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, Dialog, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError, TenantScopeLabel } from '../identity/IdentityShared';
import { listFieldPolicies, saveFieldPolicy, type FieldMaskingRule } from './api';

export function FieldPoliciesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const [editing, setEditing] = useState<FieldMaskingRule | null>(null);
  const query = useQuery({ queryKey: scope.key('gov', 'field-policies'), queryFn: ({ signal }) => listFieldPolicies(base, signal), enabled: scope.can('iam.field_policy.view') });
  if (!scope.can('iam.field_policy.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('governance.fieldsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('governance.fieldsDesc')}</p></div>
    <TenantScopeLabel />
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((r) => <article key={r.fieldKey} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div className="space-y-1"><h2 className="font-mono text-sm font-medium">{r.fieldKey}</h2>
          <p className="text-xs text-fg-muted">{r.classification} · {t('governance.strategy')}: {r.maskStrategy} · {t('governance.unmaskKey')}: {r.unmaskPermissionKey}</p></div>
        {scope.can('iam.field_policy.configure') ? <Button onClick={() => setEditing(r)}>{t('governance.updateStrategy')}</Button> : null}
      </article>)}</div>}
    {editing ? <EditFieldPolicyDialog rule={editing} onClose={() => setEditing(null)} onSaved={() => { setEditing(null); void client.invalidateQueries({ queryKey: scope.key('gov', 'field-policies') }); }} /> : null}
  </section>;
}

function EditFieldPolicyDialog({ rule, onClose, onSaved }: { rule: FieldMaskingRule; onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [strategy, setStrategy] = useState(rule.maskStrategy);
  const [reason, setReason] = useState('');
  const mutation = useMutation({ mutationFn: () => saveFieldPolicy(tenantBasePath(scope.tenantId), rule, strategy, reason.trim(), key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={rule.fieldKey}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!reason.trim()} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'common.save')}</Button></>}>
    <div className="space-y-3"><TenantScopeLabel />
      <Field label={t('governance.strategy')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={strategy} disabled={locked} onChange={(e) => { setStrategy(e.target.value); key.rotate(); }}>
        <option value="full">full</option><option value="last4">last4</option><option value="email_partial">email_partial</option></select></Field>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}
