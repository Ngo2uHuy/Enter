import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, Dialog, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError, TenantScopeLabel } from '../identity/IdentityShared';
import { listSodRules, saveSodRule, type SodRuleDefinition } from './api';

export function SodRulesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const [editing, setEditing] = useState<SodRuleDefinition | null>(null);
  const query = useQuery({ queryKey: scope.key('gov', 'sod-rules'), queryFn: ({ signal }) => listSodRules(base, signal), enabled: scope.can('iam.sod_rule.view') });
  if (!scope.can('iam.sod_rule.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('governance.sodTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('governance.sodDesc')}</p></div>
    <TenantScopeLabel />
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((r) => <article key={r.ruleId} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div className="min-w-0 space-y-1"><h2 className="font-medium">{r.ruleId} · {r.conflictPair}</h2>
          <p className="text-xs text-fg-muted">{r.hardBlockLocked ? t('governance.hardBlock') : t('governance.warnLevel')} · {r.enforcement} ({r.enabled ? 'ON' : 'OFF'})</p>
          <p className="text-xs text-fg-muted">{r.risk} — {r.compensatingControl}</p></div>
        {!r.hardBlockLocked && scope.can('iam.sod_rule.configure') ? <Button onClick={() => setEditing(r)}>{t('governance.tightenToBlock')}</Button> : null}
      </article>)}</div>}
    {editing ? <EditSodRuleDialog rule={editing} onClose={() => setEditing(null)} onSaved={() => { setEditing(null); void client.invalidateQueries({ queryKey: scope.key('gov', 'sod-rules') }); }} /> : null}
  </section>;
}

function EditSodRuleDialog({ rule, onClose, onSaved }: { rule: SodRuleDefinition; onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [enforcement, setEnforcement] = useState(rule.enforcement);
  const [reason, setReason] = useState('');
  const mutation = useMutation({ mutationFn: () => saveSodRule(tenantBasePath(scope.tenantId), rule, { enforcement, enabled: true, reason: reason.trim() }, key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={rule.ruleId}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!reason.trim()} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'common.save')}</Button></>}>
    <div className="space-y-3"><TenantScopeLabel />
      <Field label="Enforcement" required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={enforcement} disabled={locked} onChange={(e) => { setEnforcement(e.target.value); key.rotate(); }}>
        <option value="warn">warn (CB)</option><option value="block">block (CC)</option></select></Field>
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(e) => { setReason(e.target.value); key.rotate(); }} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}
