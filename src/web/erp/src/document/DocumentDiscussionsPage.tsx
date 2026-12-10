import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { createTask, listTasks } from './api';

export function DocumentDiscussionsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [entityType, setEntityType] = useState('journal');
  const [entityId, setEntityId] = useState('');
  const [title, setTitle] = useState('');
  const [assignee, setAssignee] = useState('');
  const query = useQuery({ queryKey: scope.key('doc', 'tasks'), queryFn: ({ signal }) => listTasks(base, signal), enabled: scope.can('doc.comment.view') });
  const createMut = useMutation({ mutationFn: () => createTask(base, { entityType: entityType.trim(), entityId: entityId.trim(), title: title.trim(), assignedTo: assignee.trim(), dueAt: null }, key.get()), retry: false, onSuccess: () => { setOpen(false); setTitle(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('doc', 'tasks') }); } });
  if (!scope.can('doc.comment.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('documents.discussionsTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('documents.discussionsDesc')}</p></div>
      {scope.can('doc.task.create') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('documents.createTask')}</Button> : null}
    </div>
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((item) => <article key={item.id} className="p-4">
        <h2 className="font-medium">{item.title} ({item.status})</h2>
        <p className="text-xs text-fg-muted">{item.entityType} · assignee {item.assignedTo}</p>
      </article>)}</div> : <EmptyState title={t('documents.noTasks')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('documents.createTask')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={createMut.isPending} disabled={!entityId.trim() || !title.trim() || !assignee.trim()} onClick={() => createMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('workflow.documentType')} required><Input value={entityType} onChange={(e) => { setEntityType(e.target.value); key.rotate(); }} /></Field>
        <Field label="Entity ID (UUID)" required><Input value={entityId} onChange={(e) => { setEntityId(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('documents.taskTitle')} required><Input value={title} onChange={(e) => { setTitle(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('documents.assigneeUserId')} required><Input value={assignee} onChange={(e) => { setAssignee(e.target.value); key.rotate(); }} /></Field>
        {createMut.isError ? <IamMutationError error={createMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
