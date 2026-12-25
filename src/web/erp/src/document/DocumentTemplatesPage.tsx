import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, Dialog, EmptyState, ErrorState, Field, Input, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { IamMutationError } from '../identity/IdentityShared';
import { PrintVoucherModal, type PrintVoucherData } from '../operations/PrintVoucherModal';
import { activateTemplate, createTemplate, listTemplates, type DocumentTemplateDto } from './api';

export function DocumentTemplatesPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [open, setOpen] = useState(false);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [docType, setDocType] = useState('invoice');
  const [body, setBody] = useState('<html><body>{{documentNumber}}</body></html>');
  const [previewDoc, setPreviewDoc] = useState<PrintVoucherData | null>(null);
  const query = useQuery({ queryKey: scope.key('doc', 'templates'), queryFn: ({ signal }) => listTemplates(base, signal), enabled: scope.can('doc.template.view') });
  const createMut = useMutation({ mutationFn: () => createTemplate(base, { code: code.trim(), name: name.trim(), documentType: docType.trim(), locale: 'vi-VN', templateBody: body }, key.get()), retry: false, onSuccess: () => { setOpen(false); setCode(''); setName(''); key.rotate(); void client.invalidateQueries({ queryKey: scope.key('doc', 'templates') }); } });
  const actMut = useMutation({ mutationFn: (tpl: DocumentTemplateDto) => activateTemplate(base, tpl, key.get()), retry: false, onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('doc', 'templates') }); } });
  if (!scope.can('doc.template.view')) return <PermissionDeniedState />;
  return <section className="mx-auto mt-3 max-w-6xl space-y-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div><h1 className="text-2xl font-semibold tracking-tight">{t('documents.templatesTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('documents.templatesDesc')}</p></div>
      {scope.can('doc.template.configure') ? <Button variant="primary" onClick={() => setOpen(true)}>{t('documents.createTemplate')}</Button> : null}
    </div>
    {actMut.isError ? <IamMutationError error={actMut.error} /> : null}
    {query.isPending ? <LoadingState /> : query.isError ? <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />
      : query.data.items.length ? <div className="divide-y divide-line rounded-surface border border-line bg-surface">{query.data.items.map((tpl) => <article key={tpl.id} className="flex flex-wrap items-center justify-between gap-3 p-4">
        <div><h2 className="font-medium">{tpl.code} v{tpl.versionNo} — {tpl.name} ({tpl.status})</h2>
          <p className="text-xs text-fg-muted">{tpl.documentType} · {tpl.locale} · sha256 {tpl.checksum.slice(0, 12)}</p></div>
        <div className="flex flex-wrap items-center gap-2">
          <Button variant="secondary" onClick={() => setPreviewDoc({
            formCode: `Mẫu ${tpl.code} (v${tpl.versionNo})`,
            title: tpl.name.toUpperCase(),
            voucherNo: `${tpl.code}-DEMO-001`,
            voucherDate: new Date().toISOString().slice(0, 10),
            status: tpl.status,
            meta: [
              { label: 'Loại chứng từ', value: tpl.documentType },
              { label: 'Ngôn ngữ mẫu', value: tpl.locale },
              { label: 'Mã kiểm tra (SHA-256)', value: tpl.checksum.slice(0, 16) },
            ],
            columns: [
              { key: 'item', label: 'Hàng hóa / Nội dung mẫu' },
              { key: 'uom', label: 'ĐVT', align: 'center' },
              { key: 'qty', label: 'Số lượng', align: 'right' },
              { key: 'amount', label: 'Thành tiền (VND)', align: 'right' },
            ],
            rows: [
              { item: 'Tủ điện công nghiệp 3 pha 100A (Mẫu in thử)', uom: 'Bộ', qty: '10', amount: '48,500,000' },
              { item: 'Vỏ tủ thép sơn tĩnh điện CNC (Mẫu in thử)', uom: 'Cái', qty: '10', amount: '12,000,000' },
            ],
            totals: [{ label: 'Tổng cộng (VND)', value: '60,500,000 VND' }],
            signatures: ['Người lập phiếu', 'Kế toán trưởng', 'Giám đốc'],
          })}>Xem & In thử A4</Button>
          {tpl.status === 'draft' && scope.can('doc.template.configure') ? <Button pending={actMut.isPending} onClick={() => actMut.mutate(tpl)}>{t('documents.activateTemplate')}</Button> : null}
        </div>
      </article>)}</div> : <EmptyState title={t('documents.noTemplates')} />}
    <PrintVoucherModal voucher={previewDoc} onClose={() => setPreviewDoc(null)} />
    {open ? <Dialog open onOpenChange={(o) => { if (!o) setOpen(false); }} title={t('documents.createTemplate')}
      footer={<><Button onClick={() => setOpen(false)}>{t('common.cancel')}</Button><Button variant="primary" pending={createMut.isPending} disabled={!code.trim() || !name.trim()} onClick={() => createMut.mutate()}>{t('common.save')}</Button></>}>
      <div className="space-y-3"><Field label={t('foundation.code')} required><Input value={code} onChange={(e) => { setCode(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('foundation.name')} required><Input value={name} onChange={(e) => { setName(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('workflow.documentType')} required><Input value={docType} onChange={(e) => { setDocType(e.target.value); key.rotate(); }} /></Field>
        <Field label={t('documents.templateBody')} required><Input value={body} onChange={(e) => { setBody(e.target.value); key.rotate(); }} /></Field>
        {createMut.isError ? <IamMutationError error={createMut.error} /> : null}</div>
    </Dialog> : null}
  </section>;
}
