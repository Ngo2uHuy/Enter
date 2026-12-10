import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { Button, ConfirmDialog, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState, cn } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';
import { useDirtyGuard } from '../context/DirtyGuard';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError, isUncertainMutationOutcome as uncertain } from '../api/problem';
import { TenantScopeLabel, IamMutationError as MutationError } from './IdentityShared';
import { companyKeyPrefix } from '../api/queryKeys';
import { approveRole, getRole, permissionCatalog, retireRole, roleChanges, roles, saveRole, type IamChange, type IamRole } from './api';

const normalize = (text: string) => text.normalize('NFD').replace(/\p{M}/gu, '').replace(/[đĐ]/g, 'd').toLowerCase();

/** IAM-03: quản trị tenant, không có quyền tự grant hoặc bỏ bước duyệt từ UI. */
export function RolesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = tenantBasePath(scope.tenantId);
  const client = useQueryClient();
  const [after, setAfter] = useState<string>();
  const [selected, setSelected] = useState<string>();
  const [editing, setEditing] = useState<{ role: IamRole | null } | null>(null);
  const query = useQuery({ queryKey: scope.key('iam', 'roles', after), queryFn: ({ signal }) => roles(base, after, signal), enabled: scope.can('iam.role.view') });
  if (!scope.can('iam.role.view')) return <PermissionDeniedState />;
  if (query.isPending) return <LoadingState />;
  if (query.isError) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  const current = selected ?? query.data.items[0]?.id;
  return <section className="mx-auto mt-3 max-w-6xl">
    <div className="flex flex-wrap items-start justify-between gap-3"><div><h1 className="text-2xl font-semibold tracking-tight">{t('iam.title')}</h1><p className="mt-1 text-sm text-fg-muted">{t('iam.description')}</p></div>
      {scope.can('iam.role.create') ? <Button variant="primary" onClick={() => setEditing({ role: null })}>{t('iam.create')}</Button> : null}
    </div>
    <div className="mt-3"><TenantScopeLabel /></div>
    <div className="mt-6 grid gap-6 lg:grid-cols-[16rem_minmax(0,1fr)]">
      <nav aria-label={t('iam.title')} className="space-y-2">
        {query.data.items.map((item) => <button key={item.id} type="button" aria-current={item.id === current ? 'page' : undefined}
          className={cn('block min-h-11 w-full rounded-control px-3 py-2 text-left text-sm hover:bg-muted', current === item.id && 'bg-accent-soft text-accent')}
          onClick={() => setSelected(item.id)}><span className="block font-medium">{item.name}</span><span className="text-xs text-fg-muted">{item.code}</span></button>)}
        <div className="flex gap-2">{after ? <Button onClick={() => { setAfter(undefined); setSelected(undefined); }}>{t('iam.firstPage')}</Button> : null}
          {query.data.nextCursor ? <Button onClick={() => { setAfter(query.data.nextCursor ?? undefined); setSelected(undefined); }}>{t('iam.nextPage')}</Button> : null}</div>
      </nav>
      {current ? <RoleDetail key={current} id={current} onEdit={(role) => setEditing({ role })} /> : <EmptyState title={t('iam.noRoles')} />}
    </div>
    {editing ? <RoleEditor current={editing.role} onClose={() => setEditing(null)} onSaved={(role) => {
      setSelected(role.id); setEditing(null); void client.invalidateQueries({ queryKey: scope.key('iam') });
      void client.invalidateQueries({ queryKey: companyKeyPrefix(scope.tenantId, scope.companyId) });
    }} /> : null}
  </section>;
}

function RoleDetail({ id, onEdit }: { id: string; onEdit: (role: IamRole) => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const session = useSession();
  const base = tenantBasePath(scope.tenantId);
  const [before, setBefore] = useState<string>();
  const [review, setReview] = useState<{ role: IamRole; change: IamChange | null } | null>(null);
  const query = useQuery({ queryKey: scope.key('iam', 'role', id), queryFn: ({ signal }) => getRole(base, id, signal) });
  const changes = useQuery({ queryKey: scope.key('iam', 'changes', id, before), queryFn: ({ signal }) => roleChanges(base, id, before, signal) });
  if (query.isPending) return <LoadingState />;
  if (query.isError) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  const role = query.data;
  return <div className="min-w-0 space-y-5">
    <article className="rounded-surface border border-line bg-surface p-5">
      <div className="flex flex-wrap items-start justify-between gap-3"><div><h2 className="font-semibold">{role.name}</h2><p className="mt-1 text-xs text-fg-muted">{role.code} · {t('iam.policyVersion')} {role.policyVersion}</p></div>
        <span className="rounded-control bg-muted px-2 py-1 text-xs">{t(`iam.states.${role.policyVersion === 0 ? 'pending_approval' : role.state}`)}</span></div>
      <h3 className="mb-2 mt-4 text-sm font-medium">{t('iam.currentPermissions')}</h3>
      <PermissionList values={role.permissions} />
      {role.state === 'active' && scope.can('iam.role.edit') ? <div className="mt-4 flex flex-wrap gap-2">
        <Button onClick={() => onEdit(role)}>{t('iam.edit')}</Button><Button variant="danger" onClick={() => setReview({ role, change: null })}>{t('iam.retire')}</Button>
      </div> : null}
    </article>
    <section><h2 className="mb-3 font-semibold">{t('iam.changes')}</h2>
      {changes.isPending ? <LoadingState /> : changes.isError ? <ErrorState problem={isApiError(changes.error) ? changes.error.toProblem() : null} onRetry={() => void changes.refetch()} /> : changes.data.items.length ? <ol className="divide-y divide-line rounded-surface border border-line bg-surface">
        {changes.data.items.map((change) => <li className="space-y-2 p-4" key={change.id}>
          <div className="flex flex-wrap gap-2 text-sm"><span className="font-medium">{t('iam.revision')} {change.revision}</span><span className="text-fg-muted">{t(`iam.states.${change.status}`)}</span></div>
          <p className="break-words text-sm text-fg-muted">{change.reason}</p>
          <p className="text-sm">{t('iam.proposedName')}: {change.name}</p>
          <PermissionList values={change.permissions} />
          {role.state === 'active' && change.status === 'pending_approval' && change.proposedBy !== session.user.id && scope.can('iam.grant.approve_sensitive')
            ? <Button onClick={() => setReview({ role, change })}>{t('iam.review')}</Button> : null}
        </li>)}
      </ol> : <EmptyState title={t('iam.noChanges')} />}
      {changes.data ? <div className="mt-3 flex gap-2">{before ? <Button onClick={() => setBefore(undefined)}>{t('iam.latest')}</Button> : null}{changes.data.nextCursor ? <Button onClick={() => setBefore(changes.data.nextCursor ?? undefined)}>{t('iam.older')}</Button> : null}</div> : null}
    </section>
    {review ? <RoleReview role={review.role} change={review.change} onClose={() => setReview(null)} /> : null}
  </div>;
}

function PermissionList({ values }: { values: readonly string[] }) {
  const { t } = useTranslation();
  return values.length ? <ul className="grid gap-1 text-xs sm:grid-cols-2">{values.map((value) => <li key={value} className="break-all font-mono text-fg-muted">{value}</li>)}</ul> : <p className="text-sm text-fg-muted">{t('iam.noPermissions')}</p>;
}

function RoleEditor({ current, onClose, onSaved }: { current: IamRole | null; onClose: () => void; onSaved: (role: IamRole) => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const base = tenantBasePath(scope.tenantId);
  const key = useIdempotencyKey();
  const [code, setCode] = useState(current?.code ?? '');
  const [name, setName] = useState(current?.name ?? '');
  const [chosen, setChosen] = useState<string[]>(current ? [...current.permissions] : []);
  const [reason, setReason] = useState('');
  const [search, setSearch] = useState('');
  const [dirty, setDirty] = useState(false);
  const [discard, setDiscard] = useState(false);
  const catalog = useQuery({ queryKey: scope.key('iam', 'permission-catalog'), queryFn: ({ signal }) => permissionCatalog(base, signal) });
  const mutation = useMutation({ mutationFn: () => saveRole(base, current, { code, name: name.trim(), permissions: [...chosen].sort(), reason: reason.trim() }, key.get()), retry: false, onSuccess: (result) => onSaved(result.role) });
  const locked = mutation.isPending || uncertain(mutation.error);
  useDirtyGuard(dirty, locked);
  const edit = () => { setDirty(true); key.rotate(); mutation.reset(); };
  const close = () => { if (locked) return; if (dirty) setDiscard(true); else onClose(); };
  const filtered = catalog.data?.filter((option) => normalize(`${option.key} ${option.description}`).includes(normalize(search))) ?? [];
  return <><Dialog open onOpenChange={(open) => { if (!open) close(); }} title={t(current ? 'iam.edit' : 'iam.create')} description={t('iam.editHint')}
    footer={<><Button disabled={locked} onClick={close}>{t('common.cancel')}</Button><Button variant="primary" pending={mutation.isPending} disabled={!code || !name.trim() || !reason.trim() || !catalog.data} onClick={() => mutation.mutate()}>{t(uncertain(mutation.error) ? 'iam.retry' : 'iam.saveProposal')}</Button></>}>
    <div className="space-y-4">
      <TenantScopeLabel />
      <div className="grid gap-3 sm:grid-cols-2"><Field label={t('iam.code')} required><Input value={code} maxLength={50} readOnly={current !== null} disabled={locked} onChange={(event) => { edit(); setCode(event.target.value); }} /></Field>
        <Field label={t('iam.name')} required><Input value={name} maxLength={200} disabled={locked} onChange={(event) => { edit(); setName(event.target.value); }} /></Field></div>
      {catalog.isPending ? <LoadingState /> : catalog.isError ? <ErrorState problem={isApiError(catalog.error) ? catalog.error.toProblem() : null} onRetry={() => void catalog.refetch()} /> : <fieldset disabled={locked}>
        <legend className="mb-2 text-sm font-medium">{t('iam.permissions')}</legend>
        <Input aria-label={t('iam.searchPermissions')} placeholder={t('iam.searchPermissions')} value={search} onChange={(event) => setSearch(event.target.value)} />
        <div className="mt-2 max-h-72 overflow-y-auto rounded-control border border-line">
          {filtered.map((option) => <label htmlFor={`iam-permission-${option.key}`} className="flex min-h-11 cursor-pointer items-start gap-3 border-b border-line px-3 py-2 last:border-b-0 hover:bg-muted" key={option.key}>
            <input id={`iam-permission-${option.key}`} type="checkbox" className="mt-1 size-4 shrink-0 accent-accent" checked={chosen.includes(option.key)} onChange={(event) => { edit(); setChosen((previous) => event.target.checked ? [...previous, option.key] : previous.filter((value) => value !== option.key)); }} />
            <span className="min-w-0 text-sm">{option.description}{option.sensitive ? <span className="ml-2 text-xs text-fg-muted">{t('iam.sensitive')}</span> : null}<span className="block break-all font-mono text-xs text-fg-muted">{option.key}</span></span>
          </label>)}
          {filtered.length === 0 ? <p role="status" className="p-4 text-sm text-fg-muted">{t('iam.noSearchResults')}</p> : null}
        </div>
      </fieldset>}
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(event) => { edit(); setReason(event.target.value); }} /></Field>
      {mutation.isError ? <MutationError error={mutation.error} /> : null}
    </div>
  </Dialog><ConfirmDialog open={discard} onCancel={() => setDiscard(false)} onConfirm={onClose} title={t('configuration.discardTitle')} description={t('configuration.discardDescription')} confirmLabel={t('common.confirm')} destructive /></>;
}

function RoleReview({ role, change, onClose }: { role: IamRole; change: IamChange | null; onClose: () => void }) {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const key = useIdempotencyKey();
  const [reason, setReason] = useState('');
  const added = change?.permissions.filter((permission) => !role.permissions.includes(permission)) ?? [];
  const removed = role.permissions.filter((permission) => change && !change.permissions.includes(permission));
  const mutation = useMutation({ mutationFn: async () => {
    if (change) await approveRole(tenantBasePath(scope.tenantId), role, change, reason.trim(), key.get());
    else await retireRole(tenantBasePath(scope.tenantId), role, reason.trim(), key.get());
  }, retry: false, onSuccess: () => {
      void client.invalidateQueries({ queryKey: scope.key('iam') });
      void client.invalidateQueries({ queryKey: companyKeyPrefix(scope.tenantId, scope.companyId) }); onClose();
    } });
  const locked = mutation.isPending || uncertain(mutation.error);
  useDirtyGuard(reason.trim().length > 0, locked);
  return <Dialog open onOpenChange={(open) => { if (!open && !locked) onClose(); }} title={t(change ? 'iam.review' : 'iam.retire')} description={t(change ? 'iam.reviewHint' : 'iam.retireHint')}
    footer={<><Button disabled={locked} onClick={onClose}>{t('common.cancel')}</Button><Button variant={change ? 'primary' : 'danger'} pending={mutation.isPending} disabled={!reason.trim()} onClick={() => mutation.mutate()}>{t(uncertain(mutation.error) ? 'iam.retry' : 'common.confirm')}</Button></>}>
    <div className="space-y-4"><TenantScopeLabel /><p className="font-medium">{role.code} — {role.name}</p>
      {change ? <><p className="text-sm">{t('iam.proposedName')}: {change.name}</p><div><p className="mb-1 text-sm font-medium">{t('iam.added')}</p><PermissionList values={added} /></div><div><p className="mb-1 text-sm font-medium">{t('iam.removed')}</p><PermissionList values={removed} /></div><p className="text-sm text-fg-muted">{change.reason}</p></> : null}
      <Field label={t('iam.reason')} required><Input value={reason} maxLength={500} disabled={locked} onChange={(event) => { setReason(event.target.value); key.rotate(); mutation.reset(); }} /></Field>
      {mutation.isError ? <MutationError error={mutation.error} /> : null}
    </div>
  </Dialog>;
}
