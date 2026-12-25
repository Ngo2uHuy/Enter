import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Button, DocumentFrame, EmptyState, ErrorState, LoadingState, PermissionDeniedState, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { isApiError } from '../api/problem';
import { useIdempotencyKey } from '../api/idempotency';
import { useCompanyScope } from '../session/CompanyScope';
import { FormField, SectionCard, StatusBadge, inputCls, tableWrapCls, thCls, thRightCls } from './uiHelpers';

interface WorkStep { id: string; stepCode: string; stepName: string; moldCode: string | null; targetQtyPerHour: string; }
interface ProdPlan { id: string; planNo: string; periodYm: string; itemCode: string; plannedQty: string; shiftCode: string; status: string; }
interface ProdAssign { id: string; assignNo: string; productionOrderNo: string; stepCode: string; workCenterCode: string; assignedQty: string; completedQty: string; status: string; version: number; }
interface OutsourceReq { id: string; outsourceNo: string; outsourceKind: string; productionOrderNo: string; vendorCode: string; itemOrStepCode: string; qty: string; status: string; version: number; }
interface LaborLog { id: string; productionOrderNo: string; stepCode: string; employeeCode: string; workDate: string; hoursWorked: string; goodQty: string; }
interface QmsStd { id: string; standardCode: string; standardName: string; errorCode: string; severity: string; toleranceSpec: string; }
interface AqlRule { id: string; ruleCode: string; lotMin: number; lotMax: number; inspectionLevel: string; aqlLevel: string; sampleSize: number; acceptNum: number; rejectNum: number; }
interface CapaRec { id: string; capaNo: string; sourceBatchNo: string; disposition: string; rootCause: string; correctivePlan: string; dueDate: string; status: string; version: number; }
interface ComplaintRec { id: string; complaintNo: string; customerCode: string; salesOrderRef: string; defectSummary: string; linkedCapaNo: string | null; status: string; }
interface PurSuggest { id: string; suggestNo: string; sourceRef: string; itemCode: string; suggestedQty: string; bestVendorCode: string | null; bestUnitPrice: string | null; status: string; version: number; }
interface OutsourcePo { id: string; poNo: string; outsourceReqNo: string; vendorCode: string; serviceFeeVnd: string; status: string; version: number; }
interface PriceTier { id: string; ruleCode: string; itemCode: string; minQty: string; unitPrice: string; discountPct: string; netUnitPrice: string; }
interface CompVoucher { id: string; voucherNo: string; salesOrderNo: string; customerCode: string; acceptedAmountVnd: string; completionDate: string; status: string; version: number; }
interface OrderPnl { id: string; pnlNo: string; periodYm: string; salesOrderNo: string; revenueVnd: string; cogsVnd: string; directExpenseVnd: string; netProfitVnd: string; pnlClosed: boolean; version: number; }
interface OverheadAlloc { id: string; allocNo: string; periodYm: string; basis: string; poolAmountVnd: string; targetCostCenter: string; allocatedAmountVnd: string; status: string; }
interface EinvoiceProv { id: string; providerCode: string; endpointUrl: string; vaultSecretRef: string; invoiceSeries: string; isActive: boolean; }
interface GencodeRule { id: string; objectType: string; prefix: string; dateFormat: string; seqDigits: number; nextSeq: number; }
interface CalendarDay { id: string; holidayDate: string; holidayName: string; isPaidHoliday: boolean; }
interface SavedReport { id: string; snapshotNo: string; reportCode: string; periodYm: string; checksumSha256: string; createdAt: string; }
interface ImportMap { id: string; profileCode: string; targetEntity: string; sourceFormat: string; columnMapJson: string; }

export function MfgStepsPlansPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('mfg.work_step.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [stepCode, setStepCode] = useState('STEP-CUT');
  const [stepName, setStepName] = useState('Cắt phôi CNC');
  const [moldCode, setMoldCode] = useState('MOLD-01');
  const [targetQtyPerHour, setTargetQtyPerHour] = useState('40');
  const [planNo, setPlanNo] = useState('KHSX-2026-12');
  const [itemCode, setItemCode] = useState('FG-001');
  const [plannedQty, setPlannedQty] = useState('500');

  const stepsQ = useQuery({ queryKey: scope.key('vx', 'steps'), queryFn: async ({ signal }) => (await apiFetch<WorkStep[]>(`${base}/verp-suite/mfg/work-steps`, { signal })).data, enabled: allowed });
  const plansQ = useQuery({ queryKey: scope.key('vx', 'plans'), queryFn: async ({ signal }) => (await apiFetch<ProdPlan[]>(`${base}/verp-suite/mfg/plans`, { signal })).data, enabled: allowed });
  const assignQ = useQuery({ queryKey: scope.key('vx', 'assigns'), queryFn: async ({ signal }) => (await apiFetch<ProdAssign[]>(`${base}/verp-suite/mfg/assignments`, { signal })).data, enabled: allowed });

  const stepMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/mfg/work-steps`, { method: 'POST', idempotencyKey: key.get(), body: { stepCode, stepName, moldCode: moldCode || null, targetQtyPerHour } }), onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vx', 'steps') }); } });
  const planMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/mfg/plans`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { planNo, periodYm: '2026-12', itemCode, plannedQty, shiftCode: 'CA-1' } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'plans') }); } });
  const assignMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/mfg/assignments`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { assignNo: `GV-${planNo}`, productionOrderNo: 'LSX-2026-001', stepCode, workCenterCode: 'WC-CNC-01', assignedQty: plannedQty } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'assigns') }); } });
  const compAssignMut = useMutation({
    mutationFn: (a: ProdAssign) => apiFetch(`${base}/verp-suite/mfg/assignments/${a.id}/complete`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${a.version}"`, body: { addCompletedQty: a.assignedQty },
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'assigns') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vx.mfgStepsTitle')} status="Đang hoạt động" subtitle={t('vx.mfgStepsDesc')}>
      <div className="space-y-5">
        <SectionCard title="Danh mục công đoạn, khuôn mẫu & định mức năng suất" count={stepsQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); stepMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
            <FormField label="Mã công đoạn"><input className={inputCls} value={stepCode} onChange={(e) => setStepCode(e.target.value)} /></FormField>
            <FormField label="Tên công đoạn"><input className={inputCls} value={stepName} onChange={(e) => setStepName(e.target.value)} /></FormField>
            <FormField label="Mã khuôn mẫu"><input className={inputCls} value={moldCode} onChange={(e) => setMoldCode(e.target.value)} /></FormField>
            <FormField label="Năng suất chuẩn / giờ"><input className={inputCls} value={targetQtyPerHour} onChange={(e) => setTargetQtyPerHour(e.target.value)} /></FormField>
            <div className="flex items-end"><Button type="submit" pending={stepMut.isPending}>{t('vx.addStep')}</Button></div>
          </form>
          {stepsQ.data && stepsQ.data.length > 0 ? (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Mã CĐ</th><th className={thCls}>Tên công đoạn</th><th className={thCls}>Khuôn</th><th className={thRightCls}>Năng suất/giờ</th></tr></thead><tbody className="divide-y divide-line">{stepsQ.data.map((s) => (<tr key={s.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{s.stepCode}</td><td className="px-3 py-2">{s.stepName}</td><td className="px-3 py-2">{s.moldCode ?? '—'}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(s.targetQtyPerHour, { locale: i18n.language })}</td></tr>))}</tbody></table></div>
          ) : null}
        </SectionCard>

        <SectionCard title="Kế hoạch sản xuất & giao việc tổ/máy" count={(plansQ.data?.length ?? 0) + (assignQ.data?.length ?? 0)}>
          <form onSubmit={(e) => { e.preventDefault(); planMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4">
            <FormField label="Số kế hoạch SX"><input className={inputCls} value={planNo} onChange={(e) => setPlanNo(e.target.value)} /></FormField>
            <FormField label="Mã thành phẩm"><input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} /></FormField>
            <FormField label="Sản lượng kế hoạch"><input className={inputCls} value={plannedQty} onChange={(e) => setPlannedQty(e.target.value)} /></FormField>
            <div className="flex items-end gap-2">
              <Button type="submit" pending={planMut.isPending}>{t('vx.addPlan')}</Button>
              <Button type="button" variant="secondary" pending={assignMut.isPending} onClick={() => assignMut.mutate()}>Giao việc tổ/máy</Button>
            </div>
          </form>
          {plansQ.isPending ? <LoadingState /> : plansQ.isError ? <ErrorState problem={isApiError(plansQ.error) ? plansQ.error.toProblem() : null} /> : plansQ.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Số kế hoạch</th><th className={thCls}>Kỳ</th><th className={thCls}>Thành phẩm</th><th className={thRightCls}>Sản lượng</th><th className={thCls}>Ca</th><th className={thCls}>Trạng thái</th></tr></thead><tbody className="divide-y divide-line">{plansQ.data.map((p) => (<tr key={p.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{p.planNo}</td><td className="px-3 py-2">{p.periodYm}</td><td className="px-3 py-2">{p.itemCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(p.plannedQty, { locale: i18n.language })}</td><td className="px-3 py-2">{p.shiftCode}</td><td className="px-3 py-2"><StatusBadge status={p.status} /></td></tr>))}</tbody></table></div>
          )}
          {assignQ.data && assignQ.data.length > 0 ? (
            <div className={`mt-4 ${tableWrapCls}`}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Phiếu giao việc</th><th className={thCls}>LSX / Công đoạn / Tổ máy</th><th className={thRightCls}>SL giao</th><th className={thRightCls}>Hoàn thành</th><th className={thCls}>Trạng thái</th><th className={thRightCls}>Thao tác</th></tr></thead><tbody className="divide-y divide-line">{assignQ.data.map((a) => (<tr key={a.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{a.assignNo}</td><td className="px-3 py-2">{a.productionOrderNo} · {a.stepCode} · {a.workCenterCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(a.assignedQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(a.completedQty, { locale: i18n.language })}</td><td className="px-3 py-2"><StatusBadge status={a.status} /></td><td className="px-3 py-2 text-right">{a.status !== 'done' ? <Button variant="secondary" pending={compAssignMut.isPending} onClick={() => compAssignMut.mutate(a)}>Báo cáo hoàn thành</Button> : null}</td></tr>))}</tbody></table></div>
          ) : null}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function MfgOutsourceLaborPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('mfg.outsource.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [outsourceNo, setOutsourceNo] = useState('GC-2026-001');
  const [productionOrderNo, setProductionOrderNo] = useState('LSX-2026-001');
  const [vendorCode, setVendorCode] = useState('NCC-GC01');
  const [itemOrStepCode, setItemOrStepCode] = useState('STEP-PLATE');
  const [qty, setQty] = useState('200');
  const [empCode, setEmpCode] = useState('NV-001');
  const [hoursWorked, setHoursWorked] = useState('8');

  const outQ = useQuery({ queryKey: scope.key('vx', 'outsource'), queryFn: async ({ signal }) => (await apiFetch<OutsourceReq[]>(`${base}/verp-suite/mfg/outsource`, { signal })).data, enabled: allowed });
  const labQ = useQuery({ queryKey: scope.key('vx', 'labor'), queryFn: async ({ signal }) => (await apiFetch<LaborLog[]>(`${base}/verp-suite/mfg/labor-logs`, { signal })).data, enabled: allowed });
  const outMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/mfg/outsource`, { method: 'POST', idempotencyKey: key.get(), body: { outsourceNo, outsourceKind: 'step', productionOrderNo, vendorCode, itemOrStepCode, qty } }), onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vx', 'outsource') }); } });
  const appMut = useMutation({ mutationFn: (o: OutsourceReq) => apiFetch(`${base}/verp-suite/mfg/outsource/${o.id}/approve`, { method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${o.version}"` }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'outsource') }); } });
  const labMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/mfg/labor-logs`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { productionOrderNo, stepCode: itemOrStepCode, employeeCode: empCode, workDate: '2026-12-22', hoursWorked, goodQty: qty } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'labor') }); } });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vx.mfgOutsourceTitle')} status="Đang hoạt động" subtitle={t('vx.mfgOutsourceDesc')}>
      <div className="space-y-5">
        <SectionCard title="Yêu cầu gia công ngoài (Chi tiết / Công đoạn)" count={outQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); outMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-3 lg:grid-cols-6">
            <FormField label="Số phiếu gia công"><input className={inputCls} value={outsourceNo} onChange={(e) => setOutsourceNo(e.target.value)} /></FormField>
            <FormField label="Lệnh sản xuất"><input className={inputCls} value={productionOrderNo} onChange={(e) => setProductionOrderNo(e.target.value)} /></FormField>
            <FormField label="Đơn vị gia công"><input className={inputCls} value={vendorCode} onChange={(e) => setVendorCode(e.target.value)} /></FormField>
            <FormField label="Chi tiết / Công đoạn"><input className={inputCls} value={itemOrStepCode} onChange={(e) => setItemOrStepCode(e.target.value)} /></FormField>
            <FormField label="Số lượng"><input className={inputCls} value={qty} onChange={(e) => setQty(e.target.value)} /></FormField>
            <div className="flex items-end"><Button type="submit" pending={outMut.isPending}>{t('vx.addOutsource')}</Button></div>
          </form>
          {outQ.data && outQ.data.length > 0 ? (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Số phiếu</th><th className={thCls}>LSX / Nhà gia công</th><th className={thRightCls}>Số lượng</th><th className={thCls}>Trạng thái</th><th className={thRightCls}>Thao tác</th></tr></thead><tbody className="divide-y divide-line">{outQ.data.map((o) => (<tr key={o.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{o.outsourceNo}</td><td className="px-3 py-2">{o.productionOrderNo} / {o.vendorCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(o.qty, { locale: i18n.language })}</td><td className="px-3 py-2"><StatusBadge status={o.status} /></td><td className="px-3 py-2 text-right">{o.status === 'draft' ? <Button variant="secondary" pending={appMut.isPending} onClick={() => appMut.mutate(o)}>{t('w1.approve')}</Button> : null}</td></tr>))}</tbody></table></div>
          ) : null}
        </SectionCard>

        <SectionCard title="Nhật ký nhân công sản xuất trực tiếp" count={labQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); labMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4">
            <FormField label="Mã nhân viên"><input className={inputCls} value={empCode} onChange={(e) => setEmpCode(e.target.value)} /></FormField>
            <FormField label="Số giờ công"><input className={inputCls} value={hoursWorked} onChange={(e) => setHoursWorked(e.target.value)} /></FormField>
            <FormField label="Sản lượng đạt"><input className={inputCls} value={qty} onChange={(e) => setQty(e.target.value)} /></FormField>
            <div className="flex items-end"><Button type="submit" pending={labMut.isPending}>{t('vx.addLabor')}</Button></div>
          </form>
          {labQ.isPending ? <LoadingState /> : labQ.isError ? <ErrorState problem={isApiError(labQ.error) ? labQ.error.toProblem() : null} /> : labQ.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>LSX / Công đoạn</th><th className={thCls}>Nhân viên</th><th className={thCls}>Ngày</th><th className={thRightCls}>Giờ công</th><th className={thRightCls}>SL đạt</th></tr></thead><tbody className="divide-y divide-line">{labQ.data.map((l) => (<tr key={l.id} className="hover:bg-muted/40"><td className="px-3 py-2">{l.productionOrderNo} / {l.stepCode}</td><td className="px-3 py-2">{l.employeeCode}</td><td className="px-3 py-2">{l.workDate}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(l.hoursWorked, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(l.goodQty, { locale: i18n.language })}</td></tr>))}</tbody></table></div>
          )}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function QmsStandardsAqlPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('qms.standard.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [standardCode, setStandardCode] = useState('STD-DIM-01');
  const [standardName, setStandardName] = useState('Dung sai kích thước ±0.05mm');
  const [errorCode, setErrorCode] = useState('ERR-DIM');
  const [ruleCode, setRuleCode] = useState('AQL-II-1.0-G');

  const stdQ = useQuery({ queryKey: scope.key('vx', 'qstd'), queryFn: async ({ signal }) => (await apiFetch<QmsStd[]>(`${base}/verp-suite/qms/standards`, { signal })).data, enabled: allowed });
  const aqlQ = useQuery({ queryKey: scope.key('vx', 'qaql'), queryFn: async ({ signal }) => (await apiFetch<AqlRule[]>(`${base}/verp-suite/qms/aql-rules`, { signal })).data, enabled: allowed });
  const stdMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/qms/standards`, { method: 'POST', idempotencyKey: key.get(), body: { standardCode, standardName, errorCode, severity: 'major', toleranceSpec: '±0.05mm' } }), onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vx', 'qstd') }); } });
  const aqlMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/qms/aql-rules`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { ruleCode, lotMin: 151, lotMax: 280, inspectionLevel: 'II', aqlLevel: '1.0', sampleSize: 32, acceptNum: 1, rejectNum: 2 } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'qaql') }); } });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vx.qmsStdTitle')} status="Đang hoạt động" subtitle={t('vx.qmsStdDesc')}>
      <div className="space-y-5">
        <SectionCard title="Tiêu chuẩn chất lượng & bảng mã lỗi" count={stdQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); stdMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4">
            <FormField label="Mã tiêu chuẩn"><input className={inputCls} value={standardCode} onChange={(e) => setStandardCode(e.target.value)} /></FormField>
            <FormField label="Tên tiêu chuẩn kiểm tra"><input className={inputCls} value={standardName} onChange={(e) => setStandardName(e.target.value)} /></FormField>
            <FormField label="Mã lỗi QC"><input className={inputCls} value={errorCode} onChange={(e) => setErrorCode(e.target.value)} /></FormField>
            <div className="flex items-end"><Button type="submit" pending={stdMut.isPending}>{t('vx.addStd')}</Button></div>
          </form>
          {stdQ.data && stdQ.data.length > 0 ? (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Mã</th><th className={thCls}>Tên tiêu chuẩn</th><th className={thCls}>Mã lỗi</th><th className={thCls}>Mức độ</th></tr></thead><tbody className="divide-y divide-line">{stdQ.data.map((s) => (<tr key={s.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{s.standardCode}</td><td className="px-3 py-2">{s.standardName}</td><td className="px-3 py-2">{s.errorCode}</td><td className="px-3 py-2"><StatusBadge status={s.severity} /></td></tr>))}</tbody></table></div>
          ) : null}
        </SectionCard>

        <SectionCard title="Bảng tra lấy mẫu AQL (ISO 2859-1)" count={aqlQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); aqlMut.mutate(); }} className="mb-4 flex flex-wrap items-end gap-3">
            <FormField label="Mã quy tắc AQL" className="w-56"><input className={inputCls} value={ruleCode} onChange={(e) => setRuleCode(e.target.value)} /></FormField>
            <Button type="submit" pending={aqlMut.isPending}>{t('vx.addAql')}</Button>
          </form>
          {aqlQ.isPending ? <LoadingState /> : aqlQ.isError ? <ErrorState problem={isApiError(aqlQ.error) ? aqlQ.error.toProblem() : null} /> : aqlQ.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Quy tắc</th><th className={thCls}>Cỡ lô</th><th className={thCls}>Cấp / AQL</th><th className={thRightCls}>Cỡ mẫu</th><th className={thRightCls}>Chấp nhận / Loại (Ac/Re)</th></tr></thead><tbody className="divide-y divide-line">{aqlQ.data.map((a) => (<tr key={a.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{a.ruleCode}</td><td className="px-3 py-2">{a.lotMin} – {a.lotMax}</td><td className="px-3 py-2">{a.inspectionLevel} / {a.aqlLevel}</td><td className="px-3 py-2 text-right font-semibold">{a.sampleSize}</td><td className="px-3 py-2 text-right">{a.acceptNum} / {a.rejectNum}</td></tr>))}</tbody></table></div>
          )}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function QmsCapaComplaintsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('qms.capa.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [capaNo, setCapaNo] = useState('CAPA-2026-001');
  const [sourceBatchNo, setSourceBatchNo] = useState('QC-2026-001');
  const [rootCause, setRootCause] = useState('Dao cắt mòn vượt giới hạn');
  const [correctivePlan, setCorrectivePlan] = useState('Thay dao & bổ sung kiểm tra mỗi 2 giờ');
  const [complaintNo, setComplaintNo] = useState('KN-2026-001');
  const [customerCode, setCustomerCode] = useState('KH-001');

  const capaQ = useQuery({ queryKey: scope.key('vx', 'capa'), queryFn: async ({ signal }) => (await apiFetch<CapaRec[]>(`${base}/verp-suite/qms/capa`, { signal })).data, enabled: allowed });
  const compQ = useQuery({ queryKey: scope.key('vx', 'comp'), queryFn: async ({ signal }) => (await apiFetch<ComplaintRec[]>(`${base}/verp-suite/qms/complaints`, { signal })).data, enabled: allowed });
  const capaMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/qms/capa`, { method: 'POST', idempotencyKey: key.get(), body: { capaNo, sourceBatchNo, disposition: 'rework', rootCause, correctivePlan, dueDate: '2026-12-30' } }), onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vx', 'capa') }); } });
  const closeMut = useMutation({ mutationFn: (c: CapaRec) => apiFetch(`${base}/verp-suite/qms/capa/${c.id}/verify-close`, { method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${c.version}"` }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'capa') }); } });
  const compMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/qms/complaints`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { complaintNo, customerCode, salesOrderRef: 'SO-2026-001', defectSummary: rootCause, linkedCapaNo: capaNo } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'comp') }); } });
  const resCompMut = useMutation({ mutationFn: (id: string) => apiFetch(`${base}/verp-suite/qms/complaints/${id}/resolve`, { method: 'POST', idempotencyKey: crypto.randomUUID() }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'comp') }); } });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vx.qmsCapaTitle')} status="Đang hoạt động" subtitle={t('vx.qmsCapaDesc')}>
      <div className="space-y-5">
        <SectionCard title="Phiếu hành động khắc phục phòng ngừa (CAPA)" count={capaQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); capaMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-3">
            <FormField label="Số phiếu CAPA"><input className={inputCls} value={capaNo} onChange={(e) => setCapaNo(e.target.value)} /></FormField>
            <FormField label="Lô kiểm tra QC nguồn"><input className={inputCls} value={sourceBatchNo} onChange={(e) => setSourceBatchNo(e.target.value)} /></FormField>
            <FormField label="Nguyên nhân gốc"><input className={inputCls} value={rootCause} onChange={(e) => setRootCause(e.target.value)} /></FormField>
            <FormField label="Kế hoạch khắc phục" className="sm:col-span-2"><input className={inputCls} value={correctivePlan} onChange={(e) => setCorrectivePlan(e.target.value)} /></FormField>
            <div className="flex items-end"><Button type="submit" pending={capaMut.isPending}>{t('vx.addCapa')}</Button></div>
          </form>
          {capaQ.data && capaQ.data.length > 0 ? (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Số CAPA</th><th className={thCls}>Lô QC / Hướng xử lý</th><th className={thCls}>Nguyên nhân gốc</th><th className={thCls}>Trạng thái</th><th className={thRightCls}>Thao tác</th></tr></thead><tbody className="divide-y divide-line">{capaQ.data.map((c) => (<tr key={c.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{c.capaNo}</td><td className="px-3 py-2">{c.sourceBatchNo} · <StatusBadge status={c.disposition} /></td><td className="px-3 py-2">{c.rootCause}</td><td className="px-3 py-2"><StatusBadge status={c.status} /></td><td className="px-3 py-2 text-right">{c.status !== 'verified_closed' ? <Button variant="secondary" pending={closeMut.isPending} onClick={() => closeMut.mutate(c)}>{t('vx.verifyClose')}</Button> : null}</td></tr>))}</tbody></table></div>
          ) : null}
        </SectionCard>

        <SectionCard title="Khiếu nại chất lượng khách hàng" count={compQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); compMut.mutate(); }} className="mb-4 flex flex-wrap items-end gap-3">
            <FormField label="Số phiếu khiếu nại" className="w-48"><input className={inputCls} value={complaintNo} onChange={(e) => setComplaintNo(e.target.value)} /></FormField>
            <FormField label="Mã khách hàng" className="w-44"><input className={inputCls} value={customerCode} onChange={(e) => setCustomerCode(e.target.value)} /></FormField>
            <Button type="submit" pending={compMut.isPending}>{t('vx.addComplaint')}</Button>
          </form>
          {compQ.isPending ? <LoadingState /> : compQ.isError ? <ErrorState problem={isApiError(compQ.error) ? compQ.error.toProblem() : null} /> : compQ.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Số phiếu</th><th className={thCls}>Khách hàng / Đơn bán</th><th className={thCls}>CAPA liên kết</th><th className={thCls}>Trạng thái</th><th className={thRightCls}>Thao tác</th></tr></thead><tbody className="divide-y divide-line">{compQ.data.map((c) => (<tr key={c.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{c.complaintNo}</td><td className="px-3 py-2">{c.customerCode} / {c.salesOrderRef}</td><td className="px-3 py-2 font-mono text-xs">{c.linkedCapaNo ?? '—'}</td><td className="px-3 py-2"><StatusBadge status={c.status} /></td><td className="px-3 py-2 text-right">{c.status !== 'resolved' ? <Button variant="secondary" pending={resCompMut.isPending} onClick={() => resCompMut.mutate(c.id)}>Đóng khiếu nại</Button> : null}</td></tr>))}</tbody></table></div>
          )}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function PurSalAdvancedPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('pur.suggest.manage') || scope.can('sal.price_tier.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [suggestNo, setSuggestNo] = useState('DXM-2026-001');
  const [itemCode, setItemCode] = useState('RM-STEEL-01');
  const [suggestedQty, setSuggestedQty] = useState('300');
  const [ruleCode, setRuleCode] = useState('TIER-100');
  const [voucherNo, setVoucherNo] = useState('NT-2026-001');

  const sugQ = useQuery({ queryKey: scope.key('vx', 'psug'), queryFn: async ({ signal }) => (await apiFetch<PurSuggest[]>(`${base}/verp-suite/pur/suggestions`, { signal })).data, enabled: scope.can('pur.suggest.manage') });
  const outPoQ = useQuery({ queryKey: scope.key('vx', 'outpo'), queryFn: async ({ signal }) => (await apiFetch<OutsourcePo[]>(`${base}/verp-suite/pur/outsource-pos`, { signal })).data, enabled: scope.can('pur.suggest.manage') });
  const tierQ = useQuery({ queryKey: scope.key('vx', 'ptier'), queryFn: async ({ signal }) => (await apiFetch<PriceTier[]>(`${base}/verp-suite/sal/price-tiers`, { signal })).data, enabled: scope.can('sal.price_tier.manage') });
  const compQ = useQuery({ queryKey: scope.key('vx', 'scomp'), queryFn: async ({ signal }) => (await apiFetch<CompVoucher[]>(`${base}/verp-suite/sal/completions`, { signal })).data, enabled: scope.can('sal.completion.manage') });

  const sugMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/pur/suggestions`, { method: 'POST', idempotencyKey: key.get(), body: { suggestNo, sourceRef: 'MRP-2026-12', itemCode, suggestedQty, bestVendorCode: 'NCC-01', bestUnitPrice: '45000' } }), onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vx', 'psug') }); } });
  const appSugMut = useMutation({ mutationFn: (s: PurSuggest) => apiFetch(`${base}/verp-suite/pur/suggestions/${s.id}/approve`, { method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${s.version}"` }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'psug') }); } });
  const convSugMut = useMutation({ mutationFn: (s: PurSuggest) => apiFetch(`${base}/verp-suite/pur/suggestions/${s.id}/convert`, { method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${s.version}"` }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'psug') }); } });
  const outPoMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/pur/outsource-pos`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { poNo: `POGC-${suggestNo}`, outsourceReqNo: 'GC-2026-001', vendorCode: 'NCC-GC01', serviceFeeVnd: '12000000' } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'outpo') }); } });
  const tierMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/sal/price-tiers`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { ruleCode, itemCode, minQty: '100', unitPrice: '120000', discountPct: '5' } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'ptier') }); } });
  const compMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/sal/completions`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { voucherNo, salesOrderNo: 'SO-2026-001', customerCode: 'KH-001', acceptedAmountVnd: '250000000', completionDate: '2026-12-22' } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'scomp') }); } });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vx.purSalTitle')} status="Đang hoạt động" subtitle={t('vx.purSalDesc')}>
      <div className="space-y-5">
        <SectionCard title="Đề xuất mua hàng tổng hợp & đơn đặt gia công ngoài" count={sugQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); sugMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4">
            <FormField label="Số đề xuất mua"><input className={inputCls} value={suggestNo} onChange={(e) => setSuggestNo(e.target.value)} /></FormField>
            <FormField label="Mã vật tư"><input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} /></FormField>
            <FormField label="Số lượng đề xuất"><input className={inputCls} value={suggestedQty} onChange={(e) => setSuggestedQty(e.target.value)} /></FormField>
            <div className="flex items-end gap-2">
              <Button type="submit" pending={sugMut.isPending}>{t('vx.addSuggest')}</Button>
              <Button type="button" variant="secondary" pending={outPoMut.isPending} onClick={() => outPoMut.mutate()}>Đơn gia công ({outPoQ.data?.length ?? 0})</Button>
            </div>
          </form>
          {sugQ.data && sugQ.data.length > 0 ? (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Số đề xuất</th><th className={thCls}>Mã vật tư</th><th className={thRightCls}>Số lượng</th><th className={thCls}>Trạng thái</th><th className={thRightCls}>Thao tác</th></tr></thead><tbody className="divide-y divide-line">{sugQ.data.map((s) => (<tr key={s.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{s.suggestNo}</td><td className="px-3 py-2">{s.itemCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(s.suggestedQty, { locale: i18n.language })}</td><td className="px-3 py-2"><StatusBadge status={s.status} /></td><td className="px-3 py-2 text-right"><div className="inline-flex gap-1.5">{s.status === 'draft' ? <Button variant="secondary" pending={appSugMut.isPending} onClick={() => appSugMut.mutate(s)}>{t('w1.approve')}</Button> : null}{s.status === 'approved' ? <Button variant="secondary" pending={convSugMut.isPending} onClick={() => convSugMut.mutate(s)}>Chuyển sang PO</Button> : null}</div></td></tr>))}</tbody></table></div>
          ) : null}
        </SectionCard>

        <SectionCard title="Chính sách bậc giá bán & phiếu nghiệm thu đơn hàng" count={(tierQ.data?.length ?? 0) + (compQ.data?.length ?? 0)}>
          <div className="mb-4 flex flex-wrap items-end gap-3">
            <FormField label="Mã bậc giá" className="w-44"><input className={inputCls} value={ruleCode} onChange={(e) => setRuleCode(e.target.value)} /></FormField>
            <Button variant="secondary" pending={tierMut.isPending} onClick={() => tierMut.mutate()}>{t('vx.addTier')}</Button>
            <FormField label="Số phiếu nghiệm thu" className="w-48"><input className={inputCls} value={voucherNo} onChange={(e) => setVoucherNo(e.target.value)} /></FormField>
            <Button variant="secondary" pending={compMut.isPending} onClick={() => compMut.mutate()}>{t('vx.addCompletion')}</Button>
          </div>
          {tierQ.data && tierQ.data.length > 0 ? (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Mã bậc giá</th><th className={thCls}>Mã hàng</th><th className={thRightCls}>SL tối thiểu</th><th className={thRightCls}>Đơn giá ròng</th></tr></thead><tbody className="divide-y divide-line">{tierQ.data.map((r) => (<tr key={r.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{r.ruleCode}</td><td className="px-3 py-2">{r.itemCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(r.minQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right font-semibold tabular-nums">{formatDecimal(r.netUnitPrice, { locale: i18n.language })}</td></tr>))}</tbody></table></div>
          ) : null}
          {compQ.data && compQ.data.length > 0 ? (
            <div className={`mt-4 ${tableWrapCls}`}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Số phiếu</th><th className={thCls}>Đơn bán / Khách hàng</th><th className={thRightCls}>Giá trị nghiệm thu (VND)</th><th className={thCls}>Trạng thái</th></tr></thead><tbody className="divide-y divide-line">{compQ.data.map((c) => (<tr key={c.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{c.voucherNo}</td><td className="px-3 py-2">{c.salesOrderNo} / {c.customerCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(c.acceptedAmountVnd, { locale: i18n.language })}</td><td className="px-3 py-2"><StatusBadge status={c.status} /></td></tr>))}</tbody></table></div>
          ) : null}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function FinPnlOverheadPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('fin.order_pnl.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [pnlNo, setPnlNo] = useState('PNL-2026-001');
  const [salesOrderNo, setSalesOrderNo] = useState('SO-2026-001');
  const [revenueVnd, setRevenueVnd] = useState('250000000');
  const [cogsVnd, setCogsVnd] = useState('165000000');
  const [directExpenseVnd, setDirectExpenseVnd] = useState('15000000');
  const [allocNo, setAllocNo] = useState('PB-2026-12');

  const pnlQ = useQuery({ queryKey: scope.key('vx', 'pnl'), queryFn: async ({ signal }) => (await apiFetch<OrderPnl[]>(`${base}/verp-suite/fin/order-pnl`, { signal })).data, enabled: allowed });
  const ovhQ = useQuery({ queryKey: scope.key('vx', 'ovh'), queryFn: async ({ signal }) => (await apiFetch<OverheadAlloc[]>(`${base}/verp-suite/fin/overheads`, { signal })).data, enabled: allowed });
  const pnlMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/fin/order-pnl`, { method: 'POST', idempotencyKey: key.get(), body: { pnlNo, periodYm: '2026-12', salesOrderNo, revenueVnd, cogsVnd, directExpenseVnd } }), onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vx', 'pnl') }); } });
  const closeMut = useMutation({ mutationFn: (p: OrderPnl) => apiFetch(`${base}/verp-suite/fin/order-pnl/${p.id}/close`, { method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${p.version}"` }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'pnl') }); } });
  const ovhMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/fin/overheads`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { allocNo, periodYm: '2026-12', basis: 'labor_hours', poolAmountVnd: '80000000', targetCostCenter: 'CC-FACTORY-1', allocatedAmountVnd: '50000000' } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'ovh') }); } });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vx.finPnlTitle')} status="Đang hoạt động" subtitle={t('vx.finPnlDesc')}>
      <div className="space-y-5">
        <SectionCard title="Tính lãi lỗ theo đơn hàng (Order P&L)" count={pnlQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); pnlMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-3">
            <FormField label="Số bảng tính P&L"><input className={inputCls} value={pnlNo} onChange={(e) => setPnlNo(e.target.value)} /></FormField>
            <FormField label="Đơn bán hàng"><input className={inputCls} value={salesOrderNo} onChange={(e) => setSalesOrderNo(e.target.value)} /></FormField>
            <FormField label="Doanh thu (VND)"><input className={inputCls} value={revenueVnd} onChange={(e) => setRevenueVnd(e.target.value)} /></FormField>
            <FormField label="Giá vốn (VND)"><input className={inputCls} value={cogsVnd} onChange={(e) => setCogsVnd(e.target.value)} /></FormField>
            <FormField label="Chi phí trực tiếp (VND)"><input className={inputCls} value={directExpenseVnd} onChange={(e) => setDirectExpenseVnd(e.target.value)} /></FormField>
            <div className="flex items-end"><Button type="submit" pending={pnlMut.isPending}>{t('vx.calcPnl')}</Button></div>
          </form>
          {pnlQ.data && pnlQ.data.length > 0 ? (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Số P&L</th><th className={thCls}>Đơn bán</th><th className={thRightCls}>Lợi nhuận ròng (VND)</th><th className={thCls}>Trạng thái chốt</th><th className={thRightCls}>Thao tác</th></tr></thead><tbody className="divide-y divide-line">{pnlQ.data.map((p) => (<tr key={p.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{p.pnlNo}</td><td className="px-3 py-2">{p.salesOrderNo}</td><td className="px-3 py-2 text-right font-semibold tabular-nums">{formatDecimal(p.netProfitVnd, { locale: i18n.language })}</td><td className="px-3 py-2"><StatusBadge status={p.pnlClosed ? 'closed' : 'open'} /></td><td className="px-3 py-2 text-right">{!p.pnlClosed ? <Button variant="secondary" pending={closeMut.isPending} onClick={() => closeMut.mutate(p)}>{t('vx.closePnl')}</Button> : null}</td></tr>))}</tbody></table></div>
          ) : null}
        </SectionCard>

        <SectionCard title="Phân bổ chi phí sản xuất chung" count={ovhQ.data?.length ?? 0}>
          <div className="mb-4 flex flex-wrap items-end gap-3">
            <FormField label="Số chứng từ phân bổ" className="w-52"><input className={inputCls} value={allocNo} onChange={(e) => setAllocNo(e.target.value)} /></FormField>
            <Button variant="secondary" pending={ovhMut.isPending} onClick={() => ovhMut.mutate()}>{t('vx.postOverhead')}</Button>
          </div>
          {ovhQ.data && ovhQ.data.length > 0 ? (
            <div className={tableWrapCls}><table className="w-full text-sm"><thead><tr className="border-b border-line"><th className={thCls}>Số CT</th><th className={thCls}>Tiêu thức phân bổ</th><th className={thCls}>Trung tâm chi phí</th><th className={thRightCls}>Số tiền phân bổ (VND)</th></tr></thead><tbody className="divide-y divide-line">{ovhQ.data.map((o) => (<tr key={o.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{o.allocNo}</td><td className="px-3 py-2">{o.basis}</td><td className="px-3 py-2">{o.targetCostCenter}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(o.allocatedAmountVnd, { locale: i18n.language })}</td></tr>))}</tbody></table></div>
          ) : null}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function PlatformGovExtensionsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('cfg.gencode_calendar.manage') || scope.can('tax.provider_config.manage');
  const base = scope.basePath;

  const [objectType, setObjectType] = useState('SALES_ORDER');
  const [prefix, setPrefix] = useState('SO');
  const [holidayDate, setHolidayDate] = useState('2026-09-02');
  const [holidayName, setHolidayName] = useState('Quốc khánh 2/9');
  const [snapshotNo, setSnapshotNo] = useState('SNAP-2026-12');
  const [profileCode, setProfileCode] = useState('IMP-EXCEL-SO');

  const gcQ = useQuery({ queryKey: scope.key('vx', 'gc'), queryFn: async ({ signal }) => (await apiFetch<GencodeRule[]>(`${base}/verp-suite/cfg/gencode-rules`, { signal })).data, enabled: scope.can('cfg.gencode_calendar.manage') });
  const calQ = useQuery({ queryKey: scope.key('vx', 'cal'), queryFn: async ({ signal }) => (await apiFetch<CalendarDay[]>(`${base}/verp-suite/cfg/work-calendar`, { signal })).data, enabled: scope.can('cfg.gencode_calendar.manage') });
  const taxQ = useQuery({ queryKey: scope.key('vx', 'taxp'), queryFn: async ({ signal }) => (await apiFetch<EinvoiceProv[]>(`${base}/verp-suite/tax/providers`, { signal })).data, enabled: scope.can('tax.provider_config.manage') });
  const repQ = useQuery({ queryKey: scope.key('vx', 'srep'), queryFn: async ({ signal }) => (await apiFetch<SavedReport[]>(`${base}/verp-suite/bia/saved-reports`, { signal })).data, enabled: scope.can('bia.saved_report.manage') });
  const impQ = useQuery({ queryKey: scope.key('vx', 'imap'), queryFn: async ({ signal }) => (await apiFetch<ImportMap[]>(`${base}/verp-suite/int/import-mappings`, { signal })).data, enabled: scope.can('int.import_mapping.manage') });

  const gcMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/cfg/gencode-rules`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { objectType, prefix, dateFormat: 'YYYYMM', seqDigits: 4 } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'gc') }); } });
  const calMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/cfg/work-calendar`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { holidayDate, holidayName, isPaidHoliday: true } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'cal') }); } });
  const taxMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/tax/providers`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { providerCode: 'VNPT', endpointUrl: 'https://api.vnpt-invoice.vn/v2', vaultSecretRef: 'vault://erp/tax/vnpt-prod', invoiceSeries: '1C26TAA' } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'taxp') }); } });
  const repMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/bia/saved-reports`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { snapshotNo, reportCode: 'FIN_TRIAL_BALANCE', periodYm: '2026-12', summaryJson: '{"balanced":true}' } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'srep') }); } });
  const impMut = useMutation({ mutationFn: () => apiFetch(`${base}/verp-suite/int/import-mappings`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { profileCode, targetEntity: 'sales_order', sourceFormat: 'xlsx', columnMapJson: '{"A":"order_no","B":"customer_code"}' } }), onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vx', 'imap') }); } });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vx.platformGovTitle')} status="Đang hoạt động" subtitle={t('vx.platformGovDesc')}>
      <div className="space-y-5">
        <SectionCard title="Thiết lập quy tắc sinh mã, lịch nghỉ lễ & tích hợp ngoài">
          <div className="grid gap-3 sm:grid-cols-3">
            <FormField label="Loại đối tượng chứng từ"><input className={inputCls} value={objectType} onChange={(e) => setObjectType(e.target.value)} /></FormField>
            <FormField label="Tiền tố sinh mã"><input className={inputCls} value={prefix} onChange={(e) => setPrefix(e.target.value)} /></FormField>
            <div className="flex items-end"><Button pending={gcMut.isPending} onClick={() => gcMut.mutate()}>{t('vx.addGencode')}</Button></div>
            <FormField label="Ngày nghỉ lễ"><input type="date" className={inputCls} value={holidayDate} onChange={(e) => setHolidayDate(e.target.value)} /></FormField>
            <FormField label="Tên ngày lễ"><input className={inputCls} value={holidayName} onChange={(e) => setHolidayName(e.target.value)} /></FormField>
            <div className="flex items-end"><Button variant="secondary" pending={calMut.isPending} onClick={() => calMut.mutate()}>{t('vx.addHoliday')}</Button></div>
            <FormField label="Mã bản chụp báo cáo"><input className={inputCls} value={snapshotNo} onChange={(e) => setSnapshotNo(e.target.value)} /></FormField>
            <FormField label="Mã hồ sơ ánh xạ import"><input className={inputCls} value={profileCode} onChange={(e) => setProfileCode(e.target.value)} /></FormField>
            <div className="flex flex-wrap items-end gap-2">
              <Button variant="secondary" pending={taxMut.isPending} onClick={() => taxMut.mutate()}>{t('vx.addTaxProv')}</Button>
              <Button variant="secondary" pending={repMut.isPending} onClick={() => repMut.mutate()}>{t('vx.addSnapshot')}</Button>
              <Button variant="secondary" pending={impMut.isPending} onClick={() => impMut.mutate()}>{t('vx.addImportMap')}</Button>
            </div>
          </div>
        </SectionCard>
        <div className="grid gap-4 md:grid-cols-2">
          <SectionCard title="Quy tắc sinh mã & Lịch nghỉ lễ" count={(gcQ.data?.length ?? 0) + (calQ.data?.length ?? 0)}>
            <div className="space-y-1.5 text-sm">
              {(gcQ.data ?? []).map((g) => <div key={g.id} className="font-mono text-xs">{g.objectType}: {g.prefix}-{g.dateFormat}-#{g.nextSeq}</div>)}
              {(calQ.data ?? []).map((c) => <div key={c.id} className="text-xs text-fg-muted">{c.holidayDate} — {c.holidayName}</div>)}
              {(gcQ.data?.length ?? 0) + (calQ.data?.length ?? 0) === 0 ? <p className="text-xs text-fg-muted">Chưa có thiết lập nào.</p> : null}
            </div>
          </SectionCard>
          <SectionCard title="Nhà cung cấp HĐĐT / Bản chụp báo cáo / Import" count={(taxQ.data?.length ?? 0) + (repQ.data?.length ?? 0) + (impQ.data?.length ?? 0)}>
            <div className="space-y-1.5 text-sm">
              {(taxQ.data ?? []).map((x) => <div key={x.id} className="font-mono text-xs">{x.providerCode} ({x.invoiceSeries}) → {x.vaultSecretRef}</div>)}
              {(repQ.data ?? []).map((r) => <div key={r.id} className="font-mono text-xs">{r.snapshotNo} ({r.reportCode}) sha256:{r.checksumSha256.slice(0, 12)}…</div>)}
              {(impQ.data ?? []).map((m) => <div key={m.id} className="font-mono text-xs">{m.profileCode} → {m.targetEntity} ({m.sourceFormat})</div>)}
              {(taxQ.data?.length ?? 0) + (repQ.data?.length ?? 0) + (impQ.data?.length ?? 0) === 0 ? <p className="text-xs text-fg-muted">Chưa có cấu hình nào.</p> : null}
            </div>
          </SectionCard>
        </div>
      </div>
    </DocumentFrame>
  );
}
