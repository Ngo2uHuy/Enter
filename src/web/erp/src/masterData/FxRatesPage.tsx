import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { approveFxRate, createFxRate, listFxRates } from './api';

export function FxRatesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const query = useQuery({ queryKey: scope.key('mdm', 'fx-rates'), queryFn: ({ signal }) => listFxRates(base, signal), enabled: scope.can('mdm.fx_rate.view') });
  const approve = useMutation({ mutationFn: (r: Parameters<typeof approveFxRate>[1]) => approveFxRate(base, r, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('mdm', 'fx-rates') }); } });
  if (!scope.can('mdm.fx_rate.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('masterData.fxTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('masterData.fxDesc')}</p></div>
      {scope.can('mdm.fx_rate.edit') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('masterData.createFx')}</Button> : null}
    </div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((r) => <article key={r.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{r.fromCurrency}/{r.toCurrency} = {r.rate} ({r.status})</h2><p className="text-xs text-fg-muted">{r.rateType} · {r.effectiveDate} · {r.sourceName}</p></div>
        {r.status === 'draft' && r.createdBy !== session.user.id && scope.can('mdm.fx_rate.approve') ? <Button onClick={() => approve.mutate(r)}>{t('masterData.approveFx')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('masterData.noFx')} />}
    {open ? <CreateFxDialog onClose={() => setOpen(false)} onSaved={() => { setOpen(false); void client.invalidateQueries({ queryKey: scope.key('mdm', 'fx-rates') }); }} /> : null}
  </section>;
}

function CreateFxDialog({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const key = useIdempotencyKey();
  const [fromCur, setFromCur] = useState('USD');
  const [rate, setRate] = useState('');
  const [source, setSource] = useState('Vietcombank');
  const mutation = useMutation({ mutationFn: () => createFxRate(companyBasePath(scope.tenantId, scope.companyId), { rateType: 'spot', fromCurrency: fromCur, toCurrency: 'VND', quoteBasis: 'direct', rate: rate.trim(), effectiveDate: new Date().toISOString().slice(0, 10), sourceName: source.trim() }, key.get()), retry: false, onSuccess: onSaved });
  const locked = mutation.isPending || isUncertainMutationOutcome(mutation.error);
  return <Dialog open onOpenChange={(o) => { if (!o && !locked) onClose(); }} title={t('masterData.createFx')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!rate.trim() || !source.trim()} onClick={() => mutation.mutate()}>{t('common.save')}</Button></>}>
    <div className="space-y-3"><Field label={t('masterData.fromCurrency')} required><Input value={fromCur} maxLength={3} disabled={locked} onChange={(e) => setFromCur(e.target.value)} /></Field>
      <Field label={t('masterData.rateValue')} required><Input value={rate} disabled={locked} onChange={(e) => { setRate(e.target.value); key.rotate(); }} /></Field>
      <Field label={t('masterData.source')} required><Input value={source} maxLength={100} disabled={locked} onChange={(e) => setSource(e.target.value)} /></Field>
      {mutation.isError ? <IamMutationError error={mutation.error} /> : null}</div>
  </Dialog>;
}
