import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { listLedgers } from '../finance/api';
import { approveCutover, importCutover, listCutover, lockCutover, type CutoverBatchDto } from '../finance/extendedApi';

export function CutoverPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [cutoffDate, setCutoffDate] = useState('2026-01-01');
  const [debit, setDebit] = useState('0');
  const [credit, setCredit] = useState('0');
  const [hash, setHash] = useState('');
  const ledgers = useQuery({ queryKey: scope.key('fin', 'ledgers'), queryFn: ({ signal }) => listLedgers(base, signal), enabled: scope.can('fin.ledger.view') });
  const query = useQuery({ queryKey: scope.key('int', 'cutover'), queryFn: ({ signal }) => listCutover(base, signal), enabled: scope.can('int.cutover.view') });
  const done = () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('int', 'cutover') }); };
  const impMut = useMutation({ mutationFn: () => importCutover(base, { ledgerId: ledgers.data?.items[0]?.id, cutoffDate, sourceHash: hash.trim(), glTotalDebit: debit.trim(), glTotalCredit: credit.trim() }, key.get()), retry: false, onSuccess: () => { setOpen(false); setHash(''); done(); } });
  const appMut = useMutation({ mutationFn: (b: CutoverBatchDto) => approveCutover(base, b, key.get()), retry: false, onSuccess: done });
  const lockMut = useMutation({ mutationFn: (b: CutoverBatchDto) => lockCutover(base, b, key.get()), retry: false, onSuccess: done });
  if (!scope.can('int.cutover.view')) return <PermissionDeniedState />;
  const err = appMut.error ?? lockMut.error;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('cutover.title')}</h1><p className="mt-1 text-sm text-fg-muted">{t('cutover.desc')}</p></div>
      {scope.can('int.cutover.import_opening') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('cutover.importGl')}</Button> : null}
    </div>
    {err ? <IamMutationError error={err} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((b) => <article key={b.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">Rev {b.revisionNo} · {b.cutoffDate} ({b.status})</h2>
          <p className="text-xs text-fg-muted">Dr {b.glTotalDebit} / Cr {b.glTotalCredit} · {b.reconciled ? 'reconciled' : 'pending reconcile'} · hash {b.sourceHash.slice(0, 12)}</p></div>
        <div className="flex gap-2">
          {b.status === 'reconciled' && scope.can('int.cutover.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(b)}>{t('finance.approveAction')}</Button> : null}
          {b.status === 'approved' && scope.can('int.cutover.lock') ? <Button pending={lockMut.isPending} onClick={() => lockMut.mutate(b)}>{t('cutover.lockAction')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('cutover.empty')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('cutover.importGl')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={impMut.isPending} disabled={!hash.trim()} onClick={() => impMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('cutover.cutoffDate')} required><Input value={cutoffDate} onChange={(e) => setCutoffDate(e.target.value)} /></Field>
        <div className="grid gap-3 sm:grid-cols-2"><Field label="GL Debit" required><Input value={debit} onChange={(e) => { setDebit(e.target.value); key.rotate(); }} /></Field>
          <Field label="GL Credit" required><Input value={credit} onChange={(e) => { setCredit(e.target.value); key.rotate(); }} /></Field></div>
        <Field label="Source SHA-256" required><Input value={hash} onChange={(e) => { setHash(e.target.value); key.rotate(); }} /></Field>
        {impMut.isError ? <IamMutationError error={impMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
