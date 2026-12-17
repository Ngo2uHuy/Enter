import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { languageOptions } from '@erp/configuration-contracts';
import { Button, ConfirmDialog, DecimalInput, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, Notice, PermissionDeniedState, Select, cn, formatDate, formatDecimal } from '@erp/design-system';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isConflictError, isUncertainMutationOutcome as uncertain } from '../api/problem';
import { useDirtyGuard, useIsAnyDirty, useIsAnyLocked } from '../context/DirtyGuard';
import { useCompanyScope } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';
import { configHistory, listConfig, proposeConfig, rollbackConfig, transitionConfig, type ConfigAction, type ConfigChange, type ConfigEntry, type ConfigValue } from './api';


/** CFG-01/02/03/07/08: giá trị công ty, revision và review; không phải luồng UX-01..05 đang bị khóa. */
export function ConfigurationPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const [selected, setSelected] = useState<string | null>(null);
  const [pendingKey, setPendingKey] = useState<string | null>(null);
  const isAnyDirty = useIsAnyDirty();
  const isAnyLocked = useIsAnyLocked();
  const [lockedNotice, setLockedNotice] = useState(false);
  const query = useQuery({ queryKey: scope.key('configuration'), queryFn: ({ signal }) => listConfig(scope.basePath, signal), enabled: scope.can('cfg.resolved.view') });
  if (!scope.can('cfg.resolved.view')) return <PermissionDeniedState />;
  if (query.isPending) return <LoadingState />;
  if (query.isError) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  const entries = query.data;
  const current = entries.find((entry) => entry.key === selected) ?? entries[0];
  return (
    <section className="mx-auto mt-3 max-w-6xl">
      <h1 className="text-2xl font-semibold tracking-tight">{t('configuration.title')}</h1>
      <p className="mt-1 text-sm text-fg-muted">{t('configuration.description')}</p>
      {current ? <div className="mt-6 grid gap-6 lg:grid-cols-[15rem_minmax(0,1fr)]">
        <nav aria-label={t('configuration.choose')} className="flex gap-2 overflow-x-auto lg:flex-col">
          {entries.map((entry) => <button type="button" key={entry.key} aria-current={entry.key === current.key ? 'page' : undefined}
            className={cn('shrink-0 rounded-control px-3 py-3 text-left text-sm hover:bg-muted', entry.key === current.key ? 'bg-accent-soft font-medium text-accent' : 'text-fg-muted')}
            onClick={() => { if (entry.key === current.key) return; if (isAnyLocked()) setLockedNotice(true); else if (isAnyDirty()) setPendingKey(entry.key); else setSelected(entry.key); }}>
            {t(`configuration.keys.${entry.key}`, { defaultValue: entry.description })}
          </button>)}
        </nav>
        <ConfigEditor key={current.key} entry={current} />
      </div> : <EmptyState />}
      <ConfirmDialog open={pendingKey !== null} onCancel={() => setPendingKey(null)}
        onConfirm={() => { if (isAnyLocked()) setLockedNotice(true); else setSelected(pendingKey); setPendingKey(null); }} title={t('configuration.discardTitle')}
        description={t('configuration.discardDescription')} confirmLabel={t('configuration.discard')} destructive />
      <Dialog open={lockedNotice} onOpenChange={setLockedNotice} title={t('navigation.lockedTitle')} description={t('navigation.lockedDescription')}
        footer={<Button onClick={() => setLockedNotice(false)}>{t('navigation.stay')}</Button>} />
    </section>
  );
}

function ValueFields({ value, configKey, onChange, disabled }: { value: ConfigValue; configKey: string; onChange: (value: ConfigValue) => void; disabled: boolean }) {
  const { t, i18n } = useTranslation();
  if (typeof value === 'object') return <div className="grid gap-4 sm:grid-cols-3">
    {(['n0', 'n1', 'n2'] as const).map((key) => <Field key={key} label={t(`configuration.${key}`)} hint={key === 'n0' ? t('configuration.noSelfApprove') : undefined}>
      <DecimalInput value={value[key]} scale={key === 'n0' ? 0 : 6} locale={i18n.language} readOnly={key === 'n0'} disabled={disabled} onValueChange={(next) => onChange({ ...value, [key]: next })} />
    </Field>)}
  </div>;
  if (configKey !== 'ui.density' && configKey !== 'ui.locale') return <Field label={t('configuration.value')}>
    <Input value={value} maxLength={configKey === 'finance.journal.number_series' ? 10 : 16384} disabled={disabled} onChange={(event) => onChange(event.target.value)} />
  </Field>;
  const options = configKey === 'ui.density'
    ? [{ value: 'comfortable', label: t('configuration.comfortable') }, { value: 'compact', label: t('configuration.compact') }]
    : languageOptions;
  return <Field label={t('configuration.value')}><Select options={options} value={value} disabled={disabled} onChange={(event) => onChange(event.target.value)} /></Field>;
}

function ValuePreview({ value }: { value: ConfigValue }) {
  const { t, i18n } = useTranslation();
  if (typeof value === 'string') return <span>{t(`configuration.values.${value}`, { defaultValue: value })}</span>;
  return <dl className="grid gap-2 sm:grid-cols-3">{(['n0', 'n1', 'n2'] as const).map((key) => <div key={key}><dt className="text-xs text-fg-muted">{t(`configuration.${key}`)}</dt><dd className="font-medium tabular-nums">{formatDecimal(value[key], { locale: i18n.language })}</dd></div>)}</dl>;
}

function ConfigEditor({ entry }: { entry: ConfigEntry }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const idempotency = useIdempotencyKey();
  const [value, setValue] = useState(entry.resolved.value);
  const [reason, setReason] = useState('');
  const [effective, setEffective] = useState('');
  const [base, setBase] = useState(entry.latestRevision);
  const [dirty, setDirty] = useState(false);
  const [reloadOpen, setReloadOpen] = useState(false);
  const mutation = useMutation({ mutationFn: () => proposeConfig(scope.basePath, entry.key, {
    value, reason: reason.trim(), baseRevision: base, effectiveFrom: effective ? new Date(effective).toISOString() : null,
  }, idempotency.get()), retry: false, onSuccess: (result) => {
    setBase(result.revision); setDirty(false); setReason(''); idempotency.rotate();
    void client.invalidateQueries({ queryKey: scope.key('configuration') });
  } });
  const locked = mutation.isPending || uncertain(mutation.error);
  useDirtyGuard(dirty, locked);
  const canEdit = scope.can('cfg.value.edit') && scope.can('cfg.value.view') && (!entry.sensitive || scope.can('cfg.change.submit'));
  const edit = () => { setDirty(true); idempotency.rotate(); mutation.reset(); };
  const reload = () => { setBase(entry.latestRevision); setValue(entry.resolved.value); setDirty(false); setReason(''); setEffective(''); idempotency.rotate(); mutation.reset(); setReloadOpen(false); };
  return <div className="min-w-0 space-y-6">
    <div className="rounded-surface border border-line bg-surface p-4 sm:p-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div><h2 className="font-semibold">{t(`configuration.keys.${entry.key}`, { defaultValue: entry.description })}</h2>
          <p className="mt-1 text-xs text-fg-muted">{t('configuration.source')}: {t(`configuration.sources.${entry.resolved.source}`)}</p></div>
        {entry.sensitive ? <span className="rounded-control bg-muted px-2 py-1 text-xs text-fg-muted">{t('configuration.approvalRequired')}</span> : null}
      </div>
      <div className="mt-4 border-y border-line py-4"><p className="mb-2 text-xs text-fg-muted">{t('configuration.current')}</p><ValuePreview value={entry.resolved.value} /></div>
      {canEdit ? <form className="mt-5 space-y-4" onSubmit={(event) => { event.preventDefault(); mutation.mutate(); }}>
        {typeof value === 'object' ? <p className="text-sm text-fg-muted">{t('configuration.currencyHint')}</p> : null}
        <ValueFields configKey={entry.key} value={value} disabled={locked} onChange={(next) => { edit(); setValue(next); }} />
        <Field label={t('configuration.effective')} hint={t('configuration.effectiveHint')}><Input type="datetime-local" value={effective} disabled={locked} onChange={(event) => { edit(); setEffective(event.target.value); }} /></Field>
        <Field label={t('configuration.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(event) => { edit(); setReason(event.target.value); }} /></Field>
        {mutation.isError ? <MutationError error={mutation.error} /> : null}
        {mutation.isSuccess ? <Notice tone="success" title={t('configuration.proposed')} /> : null}
        <div className="flex flex-wrap gap-2"><Button type="submit" variant="primary" pending={mutation.isPending} disabled={!reason.trim() || (base !== entry.latestRevision && !uncertain(mutation.error))}>
          {uncertain(mutation.error) ? t('configuration.retrySame') : t('configuration.propose')}
        </Button>
          {!locked && base !== entry.latestRevision ? <Button onClick={() => { if (dirty) setReloadOpen(true); else reload(); }}>{t('configuration.reload')}</Button> : null}
        </div>
        {base !== entry.latestRevision && !uncertain(mutation.error) ? <Notice tone="warning" title={t('configuration.stale')} /> : null}
      </form> : null}
    </div>
    {scope.can('cfg.revision.view') && scope.can('cfg.value.view') ? <ConfigHistory configKey={entry.key} currentValue={entry.resolved.value} latestRevision={entry.latestRevision} /> : null}
    <ConfirmDialog open={reloadOpen} onCancel={() => setReloadOpen(false)} onConfirm={reload}
      title={t('configuration.discardTitle')} description={t('configuration.reloadDiscard')} confirmLabel={t('configuration.reload')} destructive />
  </div>;
}

function MutationError({ error }: { error: unknown }) {
  const { t } = useTranslation();
  if (uncertain(error)) return <Notice tone="warning" title={t('configuration.unknown')} >{t('configuration.unknownHint')}</Notice>;
  if (isConflictError(error)) return <Notice tone="warning" title={error.problem?.title ?? t('configuration.stale')} />;
  return <ErrorState problem={isApiError(error) ? error.toProblem() : null} />;
}

function ConfigHistory({ configKey, currentValue, latestRevision }: { configKey: string; currentValue: ConfigValue; latestRevision: number }) {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const [before, setBefore] = useState<number | undefined>();
  const [selected, setSelected] = useState<{ row: ConfigChange; action: ConfigAction } | null>(null);
  const query = useQuery({ queryKey: scope.key('configuration', configKey, 'history', before), queryFn: ({ signal }) => configHistory(scope.basePath, configKey, signal, before) });
  if (query.isPending) return <LoadingState />;
  if (query.isError) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  return <section>
    <h2 className="mb-3 font-semibold">{t('configuration.history')}</h2>
    {query.data.items.length ? <ol className="divide-y divide-line rounded-surface border border-line bg-surface">
      {query.data.items.map((row) => <li key={row.id} className="space-y-3 p-4">
        <div className="flex flex-wrap items-center gap-2 text-sm"><span className="font-medium">{t('configuration.revision')} {row.revision}</span>
          <span className="rounded-control bg-muted px-2 py-1 text-xs">{t(`configuration.states.${row.status === 'approved' && !row.requiresApproval ? 'ready' : row.status}`, { defaultValue: row.status })}</span>
          <span className="text-xs text-fg-muted">{new Intl.DateTimeFormat(i18n.language, { dateStyle: 'short', timeStyle: 'short' }).format(new Date(row.effectiveFrom))}</span>
        </div>
        <ValuePreview value={row.value} /><p className="break-words text-sm text-fg-muted">{row.reason}</p>
        <div className="flex flex-wrap gap-2">
          {row.status === 'pending_approval' && scope.can('cfg.change.approve') && row.createdBy !== session.user.id ? <Button onClick={() => setSelected({ row, action: 'approve' })}>{t('configuration.actions.approve')}</Button> : null}
          {row.status === 'approved' && scope.can('cfg.change.schedule') ? <Button onClick={() => setSelected({ row, action: 'publish' })}>{t('configuration.actions.publish')}</Button> : null}
          {['pending_approval', 'approved', 'scheduled'].includes(row.status) && scope.can('cfg.change.cancel') ? <Button variant="danger" onClick={() => setSelected({ row, action: 'cancel' })}>{t('configuration.actions.cancel')}</Button> : null}
          {scope.can('cfg.revision.rollback') && scope.can('cfg.value.edit') && (!row.requiresApproval || scope.can('cfg.change.submit')) ? <Button onClick={() => setSelected({ row, action: 'rollback' })}>{t('configuration.actions.rollback')}</Button> : null}
        </div>
      </li>)}
    </ol> : <EmptyState title={t('configuration.noHistory')} />}
    <div className="mt-3 flex gap-2">{before ? <Button onClick={() => setBefore(undefined)}>{t('configuration.latest')}</Button> : null}
      {query.data.nextCursor !== null ? <Button onClick={() => setBefore(query.data.nextCursor ?? undefined)}>{t('configuration.older')}</Button> : null}</div>
    {selected ? <ConfigReview selection={selected} currentValue={currentValue} latestRevision={latestRevision} onClose={() => setSelected(null)} /> : null}
  </section>;
}

function ConfigReview({ selection, currentValue, latestRevision, onClose }: { selection: { row: ConfigChange; action: ConfigAction }; currentValue: ConfigValue; latestRevision: number; onClose: () => void }) {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const session = useSession();
  const company = session.memberships.find((membership) => membership.tenantId === scope.tenantId)?.companies.find((item) => item.id === scope.companyId);
  const intent = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const [baseRevision] = useState(latestRevision);
  const mutation = useMutation({ mutationFn: () => selection.action === 'rollback'
    ? rollbackConfig(scope.basePath, selection.row, baseRevision, reason.trim(), intent.get())
    : transitionConfig(scope.basePath, selection.row, selection.action, reason.trim(), intent.get()), retry: false,
    onSuccess: () => { void client.invalidateQueries({ queryKey: scope.key('configuration') }); void client.invalidateQueries({ queryKey: scope.key('display-settings') }); onClose(); } });
  const locked = mutation.isPending || uncertain(mutation.error);
  useDirtyGuard(reason.trim().length > 0, locked);
  return <Dialog open onOpenChange={(open) => { if (!open && !locked) onClose(); }} title={t(`configuration.actions.${selection.action}`)}
    description={t('configuration.reviewHint')} footer={<>
      <Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button>
      <Button variant={selection.action === 'cancel' ? 'danger' : 'primary'} pending={mutation.isPending} disabled={!reason.trim()} onClick={() => mutation.mutate()}>{uncertain(mutation.error) ? t('configuration.retrySame') : t('common.confirm')}</Button>
    </>}>
    <div className="space-y-4"><p className="text-sm font-medium">{company?.code} — {company?.name}</p>
      <p className="text-sm text-fg-muted">{t('configuration.effective')}: {selection.action === 'rollback' ? t('configuration.onPublish') : formatDate(selection.row.effectiveFrom, { locale: i18n.language, withTime: true })}</p>
      <div className="space-y-3 rounded-control border border-line p-3">
        <div><p className="mb-1 text-xs text-fg-muted">{t('configuration.before')}</p><ValuePreview value={currentValue} /></div>
        <div className="border-t border-line pt-3"><p className="mb-1 text-xs text-fg-muted">{t('configuration.after')}</p><ValuePreview value={selection.row.value} /></div>
      </div>
      <p className="text-sm text-fg-muted">{selection.row.reason}</p>
      <Field label={t('configuration.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(event) => { setReason(event.target.value); intent.rotate(); mutation.reset(); }} /></Field>
      {mutation.isError ? <MutationError error={mutation.error} /> : null}
    </div>
  </Dialog>;
}
