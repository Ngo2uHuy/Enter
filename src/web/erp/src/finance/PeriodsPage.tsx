import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { closeSubledger, createPeriod, hardClosePeriod, listLedgers, listPeriods, softClosePeriod, type FiscalPeriodDto } from './api';

export function PeriodsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [ledgerId, setLedgerId] = useState('');
  const [year, setYear] = useState('2026');
  const [periodNo, setPeriodNo] = useState('1');
  const [startDate, setStartDate] = useState('2026-01-01');
  const [endDate, setEndDate] = useState('2026-01-31');
  const ledgers = useQuery({ queryKey: scope.key('fin', 'ledgers'), queryFn: ({ signal }) => listLedgers(base, signal), enabled: scope.can('fin.ledger.view') });
  const query = useQuery({ queryKey: scope.key('fin', 'periods'), queryFn: ({ signal }) => listPeriods(base, signal), enabled: scope.can('fin.period.view') });
  const done = () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'periods') }); };
  const createMut = useMutation({ mutationFn: () => createPeriod(base, { ledgerId: ledgerId || ledgers.data?.items[0]?.id, fiscalYear: Number.parseInt(year, 10), periodNo: Number.parseInt(periodNo, 10), startDate, endDate }, key.get()), retry: false, onSuccess: () => { setOpen(false); done(); } });
  const subMut = useMutation({ mutationFn: (x: { id: string; sub: string }) => closeSubledger(base, x.id, x.sub, key.get()), retry: false, onSuccess: done });
  const softMut = useMutation({ mutationFn: (p: FiscalPeriodDto) => softClosePeriod(base, p, key.get()), retry: false, onSuccess: done });
  const hardMut = useMutation({ mutationFn: (p: FiscalPeriodDto) => hardClosePeriod(base, p, key.get()), retry: false, onSuccess: done });
  if (!scope.can('fin.period.view')) return <PermissionDeniedState />;
  const err = subMut.error ?? softMut.error ?? hardMut.error;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.periodsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.periodsDesc')}</p></div>
      {scope.can('fin.ledger.configure') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('finance.createPeriod')}</Button> : null}
    </div>
    {err ? <IamMutationError error={err} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((p) => <article key={p.id} className="space-y-2 p-4">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div><h2 className="font-medium">{p.fiscalYear}-P{String(p.periodNo).padStart(2, '0')} ({p.state})</h2>
            <p className="text-xs text-fg-muted">{p.startDate} → {p.endDate}</p></div>
          <div className="flex flex-wrap gap-2">
            {p.state === 'open' && scope.can('fin.period.soft_close') ? <Button pending={softMut.isPending} onClick={() => softMut.mutate(p)}>{t('finance.softClose')}</Button> : null}
            {p.state !== 'closed' && scope.can('fin.period.hard_close') ? <Button pending={hardMut.isPending} onClick={() => hardMut.mutate(p)}>{t('finance.hardClose')}</Button> : null}
          </div>
        </div>
        <div className="flex flex-wrap gap-2">{p.subledgers.map((s) => <Button key={s.subledger} disabled={s.state === 'closed' || !scope.can('fin.period.soft_close')} onClick={() => subMut.mutate({ id: p.id, sub: s.subledger })}>{s.subledger}: {s.state}</Button>)}</div>
      </article>)}</div> : <EmptyState title={t('finance.noPeriods')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('finance.createPeriod')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={createMut.isPending} onClick={() => createMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('finance.ledger')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={ledgerId || ledgers.data?.items[0]?.id || ''} onChange={(e) => setLedgerId(e.target.value)}>{(ledgers.data?.items ?? []).map((l) => <option key={l.id} value={l.id}>{l.code} — {l.name}</option>)}</select></Field>
        <div className="grid gap-3 sm:grid-cols-2"><Field label={t('finance.fiscalYear')} required><Input value={year} onChange={(e) => setYear(e.target.value)} /></Field>
          <Field label={t('finance.periodNo')} required><Input value={periodNo} onChange={(e) => setPeriodNo(e.target.value)} /></Field></div>
        <div className="grid gap-3 sm:grid-cols-2"><Field label={t('foundation.effectiveFrom')} required><Input value={startDate} onChange={(e) => setStartDate(e.target.value)} /></Field>
          <Field label={t('foundation.effectiveTo')} required><Input value={endDate} onChange={(e) => setEndDate(e.target.value)} /></Field></div>
        {createMut.isError ? <IamMutationError error={createMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
