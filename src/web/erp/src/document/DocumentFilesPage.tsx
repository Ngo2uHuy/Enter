import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { deleteFile, listFiles, uploadFile, type FileAssetDto } from './api';

export function DocumentFilesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [entityType, setEntityType] = useState('journal');
  const [entityId, setEntityId] = useState('');
  const [fileName, setFileName] = useState('');
  const [contentType, setContentType] = useState('application/pdf');
  const [cls, setCls] = useState('normal');
  const query = useQuery({ queryKey: scope.key('doc', 'files'), queryFn: ({ signal }) => listFiles(base, signal), enabled: scope.can('doc.file.view') });
  const upMut = useMutation({ mutationFn: () => uploadFile(base, { entityType: entityType.trim(), entityId: entityId.trim(), entityPosted: false, fileName: fileName.trim(), contentType: contentType.trim(), sizeBytes: 1024, sha256Hash: 'pending-sha256', storageUri: `s3://erp-files/${fileName.trim()}`, classification: cls }, key.get()), retry: false, onSuccess: () => { setOpen(false); setFileName(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('doc', 'files') }); } });
  const delMut = useMutation({ mutationFn: (f: FileAssetDto) => deleteFile(base, f, 'Removed draft attachment', key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('doc', 'files') }); } });
  if (!scope.can('doc.file.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('documents.filesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('documents.filesDesc')}</p></div>
      {scope.can('doc.file.upload') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('documents.uploadFile')}</Button> : null}
    </div>
    {delMut.isError ? <IamMutationError error={delMut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((f) => <article key={f.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{f.fileName} (v{f.versionNo} · {f.classification} · {f.scanStatus})</h2>
          <p className="text-xs text-fg-muted">{f.entityType} · {f.contentType} · {f.sizeBytes} B{f.entityPosted ? ' · posted-locked' : ''}</p></div>
        {!f.entityPosted && scope.can('doc.file.delete') ? <Button pending={delMut.isPending} onClick={() => delMut.mutate(f)}>{t('documents.deleteFile')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('documents.noFiles')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('documents.uploadFile')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={upMut.isPending} disabled={!entityId.trim() || !fileName.trim()} onClick={() => upMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('workflow.documentType')} required><Input value={entityType} onChange={(e) => { setEntityType(e.target.value); key.rotate(); }} /></Field>
        <Field label="Entity ID (UUID)" required><Input value={entityId} onChange={(e) => { setEntityId(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('documents.fileName')} required><Input value={fileName} onChange={(e) => { setFileName(e.target.value); key.rotate(); }} /></Field>
        <div className="grid gap-3 sm:grid-cols-2"><Field label="MIME" required><Input value={contentType} onChange={(e) => setContentType(e.target.value)} /></Field>
          <Field label={t('documents.classification')} required><select className="min-h-11 w-full rounded-control border border-line bg-surface px-3" value={cls} onChange={(e) => setCls(e.target.value)}><option value="normal">normal</option><option value="confidential">confidential</option><option value="restricted">restricted</option></select></Field></div>
        {upMut.isError ? <IamMutationError error={upMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
