import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { executeSign, listCerts, listSignatures, registerCert, type SignatureRequestDto } from './api';

export function DocumentSignaturesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [serial, setSerial] = useState('');
  const [subject, setSubject] = useState('');
  const [vaultRef, setVaultRef] = useState('hsm://vnpt-smartca/company-key');
  const [signerId, setSignerId] = useState('');
  const certs = useQuery({ queryKey: scope.key('doc', 'certs'), queryFn: ({ signal }) => listCerts(base, signal), enabled: scope.can('doc.sign.certificate.view') });
  const sigs = useQuery({ queryKey: scope.key('doc', 'sigs'), queryFn: ({ signal }) => listSignatures(base, signal), enabled: scope.can('doc.sign.request') });
  const regMut = useMutation({ mutationFn: () => registerCert(base, { providerCode: 'VNPT_SMARTCA', certificateSerial: serial.trim(), subjectName: subject.trim(), issuerName: 'VNPT-CA', vaultKeyRef: vaultRef.trim(), signerUserId: signerId.trim(), validFrom: new Date().toISOString(), validTo: new Date(Date.now() + 365 * 86400_000).toISOString() }, key.get()), retry: false, onSuccess: () => { setOpen(false); setSerial(''); setSubject(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('doc', 'certs') }); } });
  const signMut = useMutation({ mutationFn: (s: SignatureRequestDto) => executeSign(base, s, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('doc', 'sigs') }); } });
  if (!scope.can('doc.sign.request') && !scope.can('doc.sign.certificate.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('documents.signaturesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('documents.signaturesDesc')}</p></div>
      {scope.can('doc.sign.certificate.configure') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('documents.registerCert')}</Button> : null}
    </div>
    {signMut.isError ? <IamMutationError error={signMut.error} /> : null}
    {certs.data?.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{certs.data.items.map((c) => <article key={c.id} className="p-4">
      <h2 className="font-medium">{c.providerCode} · {c.certificateSerial} ({c.status})</h2>
      <p className="text-xs text-fg-muted">{c.subjectName} · {c.vaultKeyRef}</p>
    </article>)}</div> : null}
    {sigs.isPending ? <LoadingState /> : sigs.isError ? <ErrorState problem={isApiError(sigs.error) ? sigs.error.toProblem() : null} onRetry={() => void sigs.refetch()} />
      : sigs.data?.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{sigs.data.items.map((s) => <article key={s.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{s.entityType} · {s.providerCode} ({s.status})</h2>
          <p className="text-xs text-fg-muted">sha256 {s.documentSha256.slice(0, 16)}{s.evidenceHash ? ` · evidence ${s.evidenceHash.slice(0, 12)}` : ''}</p></div>
        {s.status === 'pending' && scope.can('doc.sign.execute') ? <Button pending={signMut.isPending} onClick={() => signMut.mutate(s)}>{t('documents.executeSign')}</Button> : null}
      </article>)}</div> : <EmptyState title={t('documents.noSignatures')} />}
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('documents.registerCert')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={regMut.isPending} disabled={!serial.trim() || !subject.trim() || !signerId.trim()} onClick={() => regMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label="Serial" required><Input value={serial} onChange={(e) => { setSerial(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('documents.certSubject')} required><Input value={subject} onChange={(e) => { setSubject(e.target.value); key.rotate(); }} /></Field>
        <Field label="Vault / HSM URI" required><Input value={vaultRef} onChange={(e) => { setVaultRef(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('documents.signerUserId')} required><Input value={signerId} onChange={(e) => { setSignerId(e.target.value); key.rotate(); }} /></Field>
        {regMut.isError ? <IamMutationError error={regMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
