import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useDirtyGuard } from '../context/DirtyGuard';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError, TenantScopeLabel } from '../identity/IdentityShared';
import { createLegalEntity, listLegalEntities, type LegalEntity } from './api';

export function LegalEntitiesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = tenantBasePath(scope.tenantId);
  const [open, setOpen] = useState(false);
  const query = useQuery({ queryKey: scope.key('fnd', 'legal-entities'), queryFn: ({ signal }) => listLegalEntities(base, undefined, signal), enabled: scope.can('fnd.legal_entity.view') });
  if (!scope.can('fnd.legal_entity.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('foundation.legalTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('foundation.legalDesc')}</p></div>
      {scope.can('fnd.legal_entity.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('foundation.createCompany')}</Button> : null}
    </div>
    <TenantScopeLabel />
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((item: LegalEntity) => <article key={item.id} className="space-y-1 p-4">
        <h2 className="font-medium">{item.code} — {item.legalName}</h2>
        <p className="text-sm text-fg-muted">{t('foundation.currency')}: {item.functionalCurrency} · {t('foundation.regime')}: {item.accountingRegime} · {item.countryCode}{item.taxRegistration ? ` · MST ${item.taxRegistration}` : ''}</p>
        {item.hasPostedJournals ? <p className="text-xs text-fg-muted">{t('foundation.postedLocked')}</p> : null}
      </article>)}</div> : <EmptyState title={t('foundation.noEntities')} />}
    {open ? <CreateLegalEntityDialog onClose={() => setOpen(false)} onSaved={() => { setOpen(false); void client.invalidateQueries({ queryKey: scope.key('fnd', 'legal-entities') }); }} /> : null}
  </section>;
}

function CreateLegalEntityDialog({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [code, setCode] = useState('');
  const [legalName, setLegalName] = useState('');
  const [tax, setTax] = useState('');
  const [currency, setCurrency] = useState('VND');
  const [regime, setRegime] = useState('TT99');
  const mutation = useMutation({
    mutationFn: () => createLegalEntity(tenantBasePath(scope.tenantId), {
      groupId: null, code: code.trim(), legalName: legalName.trim(), taxRegistration: tax.trim() || null,
      countryCode: 'VN', functionalCurrency: currency, timezone: 'Asia/Ho_Chi_Minh', fiscalYearStartMonth: 1, accountingRegime: regime,
    }, key.get()),
    retry: false, onSuccess: onSaved,
  });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  useDirtyGuard(Boolean(code.trim() || legalName.trim()), locked);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('foundation.createCompany')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!code.trim() || !legalName.trim()} onClick={() => mutation.mutate()}>{t(isUncertainMutationOutcome(mutation.error) ? 'iam.retry' : 'common.save')}</Button></>}>
    <div className="space-y-3"><TenantScopeLabel />
      <Field label={t('foundation.code')} required><Input value={code} maxLength={50} disabled={locked} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.name')} required><Input value={legalName} maxLength={200} disabled={locked} onChange={(e) => { setLegalName(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('foundation.taxCode')}><Input value={tax} maxLength={64} disabled={locked} onChange={(e) => { setTax(e.target.value); key.rotate(); }} /></Field>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label={t('foundation.currency')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={currency} disabled={locked} onChange={(e) => setCurrency(e.target.value)}><option value="VND">VND</option><option value="USD">USD</option><option value="EUR">EUR</option></select></Field>
        <Field label={t('foundation.regime')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={regime} disabled={locked} onChange={(e) => setRegime(e.target.value)}><option value="TT99">TT99</option><option value="TT133">TT133</option><option value="TT58">TT58</option></select></Field>
      </div>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}
    </div>
  </Dialog>;
}
