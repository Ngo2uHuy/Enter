import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { listLedgers } from './api';
import { approveStatutory, generateStatutory, listStatutory, type StatutoryReportDto } from './extendedApi';

export function StatutoryReportsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [regime, setRegime] = useState('TT99');
  const [role, setRole] = useState('balance_sheet');
  const ledgers = useQuery({ queryKey: scope.key('fin', 'ledgers'), queryFn: ({ signal }) => listLedgers(base, signal), enabled: scope.can('fin.ledger.view') });
  const query = useQuery({ queryKey: scope.key('fin', 'statutory'), queryFn: ({ signal }) => listStatutory(base, signal), enabled: scope.can('fin.statutory.view') });
  const genMut = useMutation({ mutationFn: () => generateStatutory(base, { ledgerId: ledgers.data?.items[0]?.id, regimeId: regime, reportRole: role, fiscalYear: 2026, periodFrom: '2026-01-01', periodTo: '2026-12-31', policyVersion: `${regime}-2026`, payloadJson: '{}' }, key.get()), retry: false, onSuccess: () => { setOpen(false); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'statutory') }); } });
  const appMut = useMutation({ mutationFn: (s: StatutoryReportDto) => approveStatutory(base, s, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('fin', 'statutory') }); } });
  if (!scope.can('fin.statutory.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('finance.statutoryTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('finance.statutoryDesc')}</p></div>
      {scope.can('fin.statutory.generate') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('finance.generateStatutory')}</Button> : null}
    </div>
    {appMut.isError ? <IamMutationError error={appMut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((s) => <article key={s.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{s.regimeId} · {s.reportRole} · {s.fiscalYear} ({s.status})</h2><p className="text-xs text-fg-muted">{s.periodFrom} → {s.periodTo} · sha256 {s.snapshotSha256.slice(0, 12)}</p></div>
        {s.status === 'generated' && scope.can('fin.statutory.approve') ? <Button pending={appMut.isPending} onClick={() => appMut.mutate(s)}>{t('finance.approveAction')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('finance.noStatutory')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('finance.generateStatutory')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={genMut.isPending} onClick={() => genMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('foundation.regime')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={regime} onChange={(e) => setRegime(e.target.value)}><option value="TT99">TT99</option><option value="TT133">TT133</option><option value="TT58">TT58 (fail-closed)</option></select></Field>
        <Field label={t('finance.reportRole')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={role} onChange={(e) => setRole(e.target.value)}><option value="balance_sheet">balance_sheet</option><option value="income_statement">income_statement</option><option value="cashflow_indirect">cashflow_indirect</option><option value="general_journal">general_journal</option></select></Field>
        {genMut.isError ? <IamMutationError error={genMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
