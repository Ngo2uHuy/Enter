import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, EmptyState, ErrorState, LoadingState, PermissionDeniedState, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { useCompanyScope } from '../session/CompanyScope';
import { FormField, SectionCard, StatusBadge, inputCls, tableWrapCls, thCls, thRightCls } from './uiHelpers';
import { PrintVoucherModal, type PrintVoucherData } from './PrintVoucherModal';
import { BarcodeLabelModal, type BarcodeLabelData } from './BarcodeLabelModal';
import { exportRowsToCsv } from './exportCsv';

interface PoAssignItem { id: string; assignmentNo: string; suggestRefNo: string; supplierCode: string; totalLanded: string; status: string; version: number; }
interface PkgItem { id: string; packageCode: string; warehouseCode: string; locationPathCode: string; itemCode: string; primaryQty: string; status: string; version: number; }
interface HandoverItem { id: string; handoverNo: string; productionOrderNo: string; fromStepCode: string; toStepCode: string; itemCode: string; handoverQty: string; acceptedQty: string; status: string; version: number; }
interface CostCalcItem { id: string; calcNo: string; periodYm: string; itemCode: string; outputQty: string; totalCost: string; unitCost: string; status: string; }
interface ClearingItem { id: string; clearingNo: string; partyCode: string; arInvoiceRef: string; apInvoiceRef: string; clearingAmount: string; status: string; }
interface AttItem { id: string; employeeCode: string; periodYm: string; standardWorkDays: string; actualWorkDays: string; paidLeaveDays: string; unpaidLeaveDays: string; missingPunchCount: number; status: string; }
interface F3PItem { id: string; sheetNo: string; periodYm: string; employeeCode: string; p3Group: string; p1PositionSalary: string; p2CompetencySalary: string; p3PerformanceSalary: string; total3PSalary: string; calcBasisSummary: string; status: string; }

export function PoAssignmentsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [assignmentNo, setAssignmentNo] = useState('PA-2026-01');
  const [suggestRefNo, setSuggestRefNo] = useState('DNM-001');
  const [supplierCode, setSupplierCode] = useState('DT-002');
  const [quotedPrice, setQuotedPrice] = useState('10000000');
  const [deliveryFee, setDeliveryFee] = useState('500000');
  const [taxAmount, setTaxAmount] = useState('1000000');

  const allowed = scope.can('pur.assignment.manage');
  const q = useQuery({
    queryKey: scope.key('vmod', 'po-assign'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: PoAssignItem[] }>(`${base}/verp-modules/po-assignments`, { signal })).data.items,
    enabled: allowed,
  });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-modules/po-assignments`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { assignmentNo, suggestRefNo, supplierCode, assigneeUserId: '00000000-0000-0000-0000-000000000001', currencyCode: 'VND', quotedPrice, deliveryFee, otherFee: '0', taxAmount },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vmod', 'po-assign') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vmod.poAssignTitle')} status="active" subtitle={t('vmod.poAssignDesc')}>
      <div className="space-y-6">
        <SectionCard title="Giao việc mua hàng & ghi nhận báo giá NCC">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-4 items-end">
            <FormField label="Số phiếu giao việc">
              <input className={inputCls} value={assignmentNo} onChange={(e) => setAssignmentNo(e.target.value)} />
            </FormField>
            <FormField label="Mã đề nghị mua">
              <input className={inputCls} value={suggestRefNo} onChange={(e) => setSuggestRefNo(e.target.value)} />
            </FormField>
            <FormField label="Mã nhà cung cấp">
              <input className={inputCls} value={supplierCode} onChange={(e) => setSupplierCode(e.target.value)} />
            </FormField>
            <FormField label="Đơn giá chào (VND)">
              <input className={inputCls} value={quotedPrice} onChange={(e) => setQuotedPrice(e.target.value)} />
            </FormField>
            <FormField label="Phí vận chuyển">
              <input className={inputCls} value={deliveryFee} onChange={(e) => setDeliveryFee(e.target.value)} />
            </FormField>
            <FormField label="Thuế GTGT">
              <input className={inputCls} value={taxAmount} onChange={(e) => setTaxAmount(e.target.value)} />
            </FormField>
            <div>
              <Button type="submit" pending={mut.isPending}>{t('vmod.createPoAssign')}</Button>
            </div>
            {mut.isError && <p className="sm:col-span-4 text-xs text-danger">{isApiError(mut.error) ? mut.error.message : 'Có lỗi xảy ra'}</p>}
          </form>
        </SectionCard>

        <SectionCard title="Danh sách phiếu giao việc mua hàng" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Số phiếu</th>
                    <th className={thCls}>Đề nghị mua</th>
                    <th className={thCls}>Nhà cung cấp</th>
                    <th className={thRightCls}>Tổng giá về kho</th>
                    <th className={thCls}>Trạng thái</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((x) => (
                    <tr key={x.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2.5 font-mono text-xs">{x.assignmentNo}</td>
                      <td className="px-3 py-2.5">{x.suggestRefNo}</td>
                      <td className="px-3 py-2.5">{x.supplierCode}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums font-medium">{formatDecimal(x.totalLanded, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5"><StatusBadge status={x.status} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function StockPackagesPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [packageCode, setPackageCode] = useState('PKG-2026-01');
  const [warehouseCode, setWarehouseCode] = useState('KHO-1');
  const [locationPathCode, setLocationPathCode] = useState('Z1/A1/R1/B1');
  const [itemCode, setItemCode] = useState('SKU-001');
  const [primaryQty, setPrimaryQty] = useState('100');
  const [labelDoc, setLabelDoc] = useState<BarcodeLabelData | null>(null);

  const allowed = scope.can('inv.package.manage');
  const q = useQuery({
    queryKey: scope.key('vmod', 'packages'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: PkgItem[] }>(`${base}/verp-modules/packages`, { signal })).data.items,
    enabled: allowed,
  });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-modules/packages`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { packageCode, warehouseCode, locationPathCode, itemCode, primaryQty, secondaryQty: '0', expiryDate: null },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vmod', 'packages') }); },
  });
  function canSplitDecimal(raw: string): boolean {
    const intPart = raw.trim().split('.')[0] ?? '0';
    try { return BigInt(intPart) >= 2n; } catch { return false; }
  }
  function halfDecimal(raw: string): string {
    const intPart = raw.trim().split('.')[0] ?? '0';
    try {
      const half = BigInt(intPart) / 2n;
      return half > 0n ? half.toString() : '1';
    } catch {
      return '1';
    }
  }
  const splitMut = useMutation({
    mutationFn: (p: PkgItem) => apiFetch(`${base}/verp-modules/packages/${p.id}/split`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${p.version}"`,
      body: { splitPrimaryQty: halfDecimal(p.primaryQty), childCodeA: `${p.packageCode}-A`, childCodeB: `${p.packageCode}-B` },
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('vmod', 'packages') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vmod.packagesTitle')} status="active" subtitle={t('vmod.packagesDesc')}>
      <div className="space-y-6">
        <SectionCard title="Tạo kiện hàng & gán vị trí kho">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-3 items-end">
            <FormField label="Mã kiện hàng">
              <input className={inputCls} value={packageCode} onChange={(e) => setPackageCode(e.target.value)} />
            </FormField>
            <FormField label="Mã kho">
              <input className={inputCls} value={warehouseCode} onChange={(e) => setWarehouseCode(e.target.value)} />
            </FormField>
            <FormField label="Vị trí (Khu/Dãy/Kệ/Ô)">
              <input className={inputCls} value={locationPathCode} onChange={(e) => setLocationPathCode(e.target.value)} />
            </FormField>
            <FormField label="Mã hàng hóa">
              <input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} />
            </FormField>
            <FormField label="Số lượng chính">
              <input className={inputCls} value={primaryQty} onChange={(e) => setPrimaryQty(e.target.value)} />
            </FormField>
            <div>
              <Button type="submit" pending={mut.isPending}>{t('vmod.createPackage')}</Button>
            </div>
            {mut.isError && <p className="sm:col-span-3 text-xs text-danger">{isApiError(mut.error) ? mut.error.message : 'Có lỗi xảy ra'}</p>}
          </form>
        </SectionCard>

        <SectionCard
          title="Danh sách kiện hàng trong kho"
          count={q.data?.length ?? 0}
          action={
            q.data && q.data.length > 0 ? (
              <Button
                variant="secondary"
                onClick={() =>
                  exportRowsToCsv(
                    'danh-sach-kien-hang.csv',
                    [
                      { header: 'Mã kiện', value: (r) => r.packageCode },
                      { header: 'Kho', value: (r) => r.warehouseCode },
                      { header: 'Vị trí', value: (r) => r.locationPathCode },
                      { header: 'Mã hàng', value: (r) => r.itemCode },
                      { header: 'Số lượng', value: (r) => r.primaryQty },
                      { header: 'Trạng thái', value: (r) => r.status },
                    ],
                    q.data,
                  )
                }
              >
                Xuất Excel (CSV)
              </Button>
            ) : null
          }
        >
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Mã kiện</th>
                    <th className={thCls}>Kho / Vị trí</th>
                    <th className={thCls}>Mã hàng</th>
                    <th className={thRightCls}>Số lượng</th>
                    <th className={thCls}>Trạng thái</th>
                    <th className={thRightCls}>Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((p) => (
                    <tr key={p.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2.5 font-mono text-xs">{p.packageCode}</td>
                      <td className="px-3 py-2.5">{p.warehouseCode} / {p.locationPathCode}</td>
                      <td className="px-3 py-2.5">{p.itemCode}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(p.primaryQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5"><StatusBadge status={p.status} /></td>
                      <td className="px-3 py-2.5 text-right">
                        <div className="inline-flex items-center gap-1.5">
                          <Button
                            variant="secondary"
                            onClick={() =>
                              setLabelDoc({
                                code: p.packageCode,
                                title: p.itemCode,
                                subtitle: `${p.warehouseCode} / ${p.locationPathCode}`,
                                details: [
                                  { label: 'Mã kiện', value: p.packageCode },
                                  { label: 'Kho / Vị trí', value: `${p.warehouseCode} — ${p.locationPathCode}` },
                                  { label: 'Số lượng', value: formatDecimal(p.primaryQty, { locale: i18n.language }) },
                                  { label: 'Trạng thái', value: p.status },
                                ],
                              })
                            }
                          >
                            In tem QR
                          </Button>
                          {p.status === 'active' && canSplitDecimal(p.primaryQty) && (
                            <Button variant="secondary" pending={splitMut.isPending} onClick={() => splitMut.mutate(p)}>{t('vmod.splitHalf')}</Button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>
      </div>
      <BarcodeLabelModal label={labelDoc} onClose={() => setLabelDoc(null)} />
    </DocumentFrame>
  );
}

export function ProductionHandoversPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [handoverNo, setHandoverNo] = useState('BG-2026-01');
  const [poNo, setPoNo] = useState('LSX-2026-01');
  const [fromStep, setFromStep] = useState('CUT');
  const [toStep, setToStep] = useState('SEW');
  const [itemCode, setItemCode] = useState('BTP-001');
  const [qty, setQty] = useState('50');

  const allowed = scope.can('mfg.handover.manage');
  const q = useQuery({
    queryKey: scope.key('vmod', 'handovers'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: HandoverItem[] }>(`${base}/verp-modules/handovers`, { signal })).data.items,
    enabled: allowed,
  });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-modules/handovers`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { handoverNo, productionOrderNo: poNo, fromStepCode: fromStep, toStepCode: toStep, itemCode, handoverQty: qty },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vmod', 'handovers') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vmod.handoversTitle')} status="active" subtitle={t('vmod.handoversDesc')}>
      <div className="space-y-6">
        <SectionCard title="Lập phiếu bàn giao bán thành phẩm giữa công đoạn">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-3 items-end">
            <FormField label="Số phiếu bàn giao">
              <input className={inputCls} value={handoverNo} onChange={(e) => setHandoverNo(e.target.value)} />
            </FormField>
            <FormField label="Lệnh sản xuất">
              <input className={inputCls} value={poNo} onChange={(e) => setPoNo(e.target.value)} />
            </FormField>
            <FormField label="Công đoạn giao">
              <input className={inputCls} value={fromStep} onChange={(e) => setFromStep(e.target.value)} />
            </FormField>
            <FormField label="Công đoạn nhận">
              <input className={inputCls} value={toStep} onChange={(e) => setToStep(e.target.value)} />
            </FormField>
            <FormField label="Mã bán thành phẩm / TP">
              <input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} />
            </FormField>
            <FormField label="Số lượng bàn giao">
              <input className={inputCls} value={qty} onChange={(e) => setQty(e.target.value)} />
            </FormField>
            <div>
              <Button type="submit" pending={mut.isPending}>{t('vmod.createHandover')}</Button>
            </div>
            {mut.isError && <p className="sm:col-span-3 text-xs text-danger">{isApiError(mut.error) ? mut.error.message : 'Có lỗi xảy ra'}</p>}
          </form>
        </SectionCard>

        <SectionCard title="Danh sách phiếu bàn giao sản xuất" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Số phiếu</th>
                    <th className={thCls}>LSX</th>
                    <th className={thCls}>Luồng công đoạn</th>
                    <th className={thRightCls}>SL giao</th>
                    <th className={thRightCls}>SL nhận</th>
                    <th className={thCls}>Trạng thái</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((h) => (
                    <tr key={h.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2.5 font-mono text-xs">{h.handoverNo}</td>
                      <td className="px-3 py-2.5">{h.productionOrderNo}</td>
                      <td className="px-3 py-2.5">{h.fromStepCode} → {h.toStepCode}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(h.handoverQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(h.acceptedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5"><StatusBadge status={h.status} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function CostingAndClearingPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const cKey = useIdempotencyKey();
  const clrKey = useIdempotencyKey();

  const [calcNo, setCalcNo] = useState('GT-2026-12');
  const [itemCode, setItemCode] = useState('TP-001');
  const [outputQty, setOutputQty] = useState('100');
  const [matCost, setMatCost] = useState('5000000');
  const [labCost, setLabCost] = useState('2000000');
  const [ovhCost, setOvhCost] = useState('1000000');
  const [clearingNo, setClearingNo] = useState('BT-2026-01');
  const [clearingAmt, setClearingAmt] = useState('1500000');

  const allowed = scope.can('fin.cost_clearing.manage');
  const costQ = useQuery({ queryKey: scope.key('vmod', 'cost-calcs'), queryFn: async ({ signal }) => (await apiFetch<{ items: CostCalcItem[] }>(`${base}/verp-modules/cost-calcs`, { signal })).data.items, enabled: allowed });
  const clrQ = useQuery({ queryKey: scope.key('vmod', 'clearings'), queryFn: async ({ signal }) => (await apiFetch<{ items: ClearingItem[] }>(`${base}/verp-modules/clearings`, { signal })).data.items, enabled: allowed });

  const costMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-modules/cost-calcs`, { method: 'POST', idempotencyKey: cKey.get(), body: { calcNo, periodYm: '2026-12', itemCode, outputQty, materialCost: matCost, laborCost: labCost, overheadCost: ovhCost } }),
    onSuccess: () => { cKey.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vmod', 'cost-calcs') }); },
  });
  const clrMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-modules/clearings`, { method: 'POST', idempotencyKey: clrKey.get(), body: { clearingNo, partyCode: 'DT-001', arInvoiceRef: 'AR-001', apInvoiceRef: 'AP-001', currencyCode: 'VND', clearingAmount: clearingAmt } }),
    onSuccess: () => { clrKey.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vmod', 'clearings') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vmod.costClearingTitle')} status="active" subtitle={t('vmod.costClearingDesc')}>
      <div className="space-y-6">
        <SectionCard title="Tính giá thành sản phẩm (NVL + Nhân công + Chi phí chung)" count={costQ.data?.length ?? 0}>
          <div className="space-y-4">
            <form onSubmit={(e) => { e.preventDefault(); costMut.mutate(); }} className="grid gap-3 sm:grid-cols-4 items-end">
              <FormField label="Số bảng tính giá thành">
                <input className={inputCls} value={calcNo} onChange={(e) => setCalcNo(e.target.value)} />
              </FormField>
              <FormField label="Mã thành phẩm">
                <input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} />
              </FormField>
              <FormField label="Sản lượng hoàn thành">
                <input className={inputCls} value={outputQty} onChange={(e) => setOutputQty(e.target.value)} />
              </FormField>
              <FormField label="Chi phí NVL trực tiếp">
                <input className={inputCls} value={matCost} onChange={(e) => setMatCost(e.target.value)} />
              </FormField>
              <FormField label="Chi phí nhân công trực tiếp">
                <input className={inputCls} value={labCost} onChange={(e) => setLabCost(e.target.value)} />
              </FormField>
              <FormField label="Chi phí sản xuất chung">
                <input className={inputCls} value={ovhCost} onChange={(e) => setOvhCost(e.target.value)} />
              </FormField>
              <div>
                <Button type="submit" pending={costMut.isPending}>{t('vmod.calcCost')}</Button>
              </div>
              {costMut.isError && <p className="sm:col-span-4 text-xs text-danger">{isApiError(costMut.error) ? costMut.error.message : 'Có lỗi xảy ra'}</p>}
            </form>
            {(costQ.data ?? []).length > 0 && (
              <div className={tableWrapCls}>
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b border-line">
                      <th className={thCls}>Số phiếu</th>
                      <th className={thCls}>Thành phẩm</th>
                      <th className={thRightCls}>Sản lượng</th>
                      <th className={thRightCls}>Tổng giá thành</th>
                      <th className={thRightCls}>Giá thành đơn vị</th>
                      <th className={thCls}>Trạng thái</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-line">
                    {(costQ.data ?? []).map((c) => (
                      <tr key={c.id} className="hover:bg-muted/30 transition-colors">
                        <td className="px-3 py-2.5 font-mono text-xs">{c.calcNo}</td>
                        <td className="px-3 py-2.5">{c.itemCode}</td>
                        <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(c.outputQty, { locale: i18n.language })}</td>
                        <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(c.totalCost, { locale: i18n.language })}</td>
                        <td className="px-3 py-2.5 text-right tabular-nums font-medium">{formatDecimal(c.unitCost, { locale: i18n.language })}</td>
                        <td className="px-3 py-2.5"><StatusBadge status={c.status} /></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </SectionCard>

        <SectionCard title="Bù trừ công nợ phải thu / phải trả (AR ↔ AP)" count={clrQ.data?.length ?? 0}>
          <div className="space-y-4">
            <form onSubmit={(e) => { e.preventDefault(); clrMut.mutate(); }} className="grid gap-3 sm:grid-cols-3 items-end">
              <FormField label="Số chứng từ bù trừ">
                <input className={inputCls} value={clearingNo} onChange={(e) => setClearingNo(e.target.value)} />
              </FormField>
              <FormField label="Số tiền bù trừ (VND)">
                <input className={inputCls} value={clearingAmt} onChange={(e) => setClearingAmt(e.target.value)} />
              </FormField>
              <div>
                <Button type="submit" variant="secondary" pending={clrMut.isPending}>{t('vmod.createClearing')}</Button>
              </div>
              {clrMut.isError && <p className="sm:col-span-3 text-xs text-danger">{isApiError(clrMut.error) ? clrMut.error.message : 'Có lỗi xảy ra'}</p>}
            </form>
            {(clrQ.data ?? []).length > 0 && (
              <div className={tableWrapCls}>
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b border-line">
                      <th className={thCls}>Số phiếu</th>
                      <th className={thCls}>Đối tượng</th>
                      <th className={thCls}>Hóa đơn đối trừ</th>
                      <th className={thRightCls}>Số tiền bù trừ</th>
                      <th className={thCls}>Trạng thái</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-line">
                    {(clrQ.data ?? []).map((c) => (
                      <tr key={c.id} className="hover:bg-muted/30 transition-colors">
                        <td className="px-3 py-2.5 font-mono text-xs">{c.clearingNo}</td>
                        <td className="px-3 py-2.5">{c.partyCode}</td>
                        <td className="px-3 py-2.5">{c.arInvoiceRef} ↔ {c.apInvoiceRef}</td>
                        <td className="px-3 py-2.5 text-right tabular-nums font-medium">{formatDecimal(c.clearingAmount, { locale: i18n.language })}</td>
                        <td className="px-3 py-2.5"><StatusBadge status={c.status} /></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function AttendanceSummaryPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [empCode, setEmpCode] = useState('NV-001');
  const [periodYm, setPeriodYm] = useState('2026-12');
  const [actualDays, setActualDays] = useState('25');
  const [paidLeave, setPaidLeave] = useState('1');
  const [missingPunch, setMissingPunch] = useState(0);

  const allowed = scope.can('hrm.attendance.manage');
  const q = useQuery({ queryKey: scope.key('vmod', 'attendance'), queryFn: async ({ signal }) => (await apiFetch<{ items: AttItem[] }>(`${base}/verp-modules/attendance`, { signal })).data.items, enabled: allowed });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-modules/attendance`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { employeeCode: empCode, periodYm, standardWorkDays: '26', actualWorkDays: actualDays, overtimeHours: '4', paidLeaveDays: paidLeave, unpaidLeaveDays: '0', sickLeaveDays: '0', missingPunchCount: missingPunch },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vmod', 'attendance') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vmod.attendanceTitle')} status="active" subtitle={t('vmod.attendanceDesc')}>
      <div className="space-y-6">
        <SectionCard title="Ghi nhận bảng tổng hợp công tháng">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-3 items-end">
            <FormField label="Mã nhân viên">
              <input className={inputCls} value={empCode} onChange={(e) => setEmpCode(e.target.value)} />
            </FormField>
            <FormField label="Kỳ công (YYYY-MM)">
              <input className={inputCls} value={periodYm} onChange={(e) => setPeriodYm(e.target.value)} />
            </FormField>
            <FormField label="Ngày công thực tế">
              <input className={inputCls} value={actualDays} onChange={(e) => setActualDays(e.target.value)} />
            </FormField>
            <FormField label="Nghỉ phép hưởng lương (P)">
              <input className={inputCls} value={paidLeave} onChange={(e) => setPaidLeave(e.target.value)} />
            </FormField>
            <FormField label="Số lần quên chấm công">
              <input className={inputCls} type="number" value={missingPunch} onChange={(e) => setMissingPunch(Number(e.target.value))} />
            </FormField>
            <div>
              <Button type="submit" pending={mut.isPending}>{t('vmod.recordAttendance')}</Button>
            </div>
            {mut.isError && <p className="sm:col-span-3 text-xs text-danger">{isApiError(mut.error) ? mut.error.message : 'Có lỗi xảy ra'}</p>}
          </form>
        </SectionCard>

        <SectionCard title="Bảng tổng hợp chấm công theo kỳ" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Nhân viên</th>
                    <th className={thCls}>Kỳ công</th>
                    <th className={thRightCls}>Công thực tế / Chuẩn</th>
                    <th className={thRightCls}>Nghỉ phép (P)</th>
                    <th className={thRightCls}>Quên chấm</th>
                    <th className={thCls}>Trạng thái</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((a) => (
                    <tr key={a.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2.5 font-mono text-xs">{a.employeeCode}</td>
                      <td className="px-3 py-2.5">{a.periodYm}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(a.actualWorkDays, { locale: i18n.language })} / {formatDecimal(a.standardWorkDays, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(a.paidLeaveDays, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{a.missingPunchCount}</td>
                      <td className="px-3 py-2.5"><StatusBadge status={a.status} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function Payroll3PPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const [sheetNo, setSheetNo] = useState('F3P-2026-12-01');
  const [empCode, setEmpCode] = useState('NV-001');
  const [p3Group, setP3Group] = useState('indirect_c');
  const [p1, setP1] = useState('10000000');
  const [p2, setP2] = useState('2000000');
  const [param1, setParam1] = useState('5000000');
  const [param2, setParam2] = useState('110');
  const [printDoc, setPrintDoc] = useState<PrintVoucherData | null>(null);

  const allowed = scope.can('pay.f3p.manage');
  const q = useQuery({ queryKey: scope.key('vmod', 'f3p'), queryFn: async ({ signal }) => (await apiFetch<{ items: F3PItem[] }>(`${base}/verp-modules/f3p`, { signal })).data.items, enabled: allowed });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-modules/f3p`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { sheetNo, periodYm: '2026-12', employeeCode: empCode, p3Group, p1Salary: p1, p2Salary: p2, param1, param2, param3: '0.2', param4: '5000000', pnlClosed: true },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('vmod', 'f3p') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('vmod.f3pTitle')} status="active" subtitle={t('vmod.f3pDesc')}>
      <div className="space-y-6">
        <SectionCard title="Tính phiếu lương 3P (Vị trí P1 + Năng lực P2 + Hiệu suất P3)">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-4 items-end">
            <FormField label="Số phiếu lương 3P">
              <input className={inputCls} value={sheetNo} onChange={(e) => setSheetNo(e.target.value)} />
            </FormField>
            <FormField label="Mã nhân viên">
              <input className={inputCls} value={empCode} onChange={(e) => setEmpCode(e.target.value)} />
            </FormField>
            <FormField label="Nhóm tính P3">
              <select className={inputCls} value={p3Group} onChange={(e) => setP3Group(e.target.value)}>
                <option value="indirect_c">Nhóm C — Gián tiếp (40–120%)</option>
                <option value="production_a">Nhóm A — Quỹ sản xuất</option>
                <option value="sales_b">Nhóm B — Hoa hồng kinh doanh</option>
              </select>
            </FormField>
            <FormField label="Lương P1 (Vị trí)">
              <input className={inputCls} value={p1} onChange={(e) => setP1(e.target.value)} />
            </FormField>
            <FormField label="Lương P2 (Năng lực)">
              <input className={inputCls} value={p2} onChange={(e) => setP2(e.target.value)} />
            </FormField>
            <FormField label="Quỹ P3 / Bậc nghề / Doanh thu">
              <input className={inputCls} value={param1} onChange={(e) => setParam1(e.target.value)} />
            </FormField>
            <FormField label="% Hiệu suất / Công / Doanh thu ĐM">
              <input className={inputCls} value={param2} onChange={(e) => setParam2(e.target.value)} />
            </FormField>
            <div>
              <Button type="submit" pending={mut.isPending}>{t('vmod.calcF3P')}</Button>
            </div>
            {mut.isError && <p className="sm:col-span-4 text-xs text-danger">{isApiError(mut.error) ? mut.error.message : 'Có lỗi xảy ra'}</p>}
          </form>
        </SectionCard>

        <SectionCard title="Bảng kết quả tính lương 3P" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Phiếu lương</th>
                    <th className={thCls}>Nhóm P3</th>
                    <th className={thRightCls}>P1 Vị trí</th>
                    <th className={thRightCls}>P2 Năng lực</th>
                    <th className={thRightCls}>P3 Hiệu suất</th>
                    <th className={thRightCls}>Tổng lương 3P</th>
                    <th className={thCls}>Diễn giải</th>
                    <th className={thRightCls}>In phiếu</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((f) => (
                    <tr key={f.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2.5 font-mono text-xs">{f.sheetNo} ({f.employeeCode})</td>
                      <td className="px-3 py-2.5">{f.p3Group === 'indirect_c' ? 'Nhóm C' : f.p3Group === 'production_a' ? 'Nhóm A' : 'Nhóm B'}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(f.p1PositionSalary, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(f.p2CompetencySalary, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(f.p3PerformanceSalary, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums font-medium">{formatDecimal(f.total3PSalary, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-xs text-fg-muted">{f.calcBasisSummary}</td>
                      <td className="px-3 py-2.5 text-right">
                        <Button variant="secondary" onClick={() => setPrintDoc({
                          formCode: 'Mẫu số PL-3P',
                          title: 'PHIẾU LƯƠNG 3P CÁ NHÂN',
                          voucherNo: f.sheetNo,
                          voucherDate: f.periodYm,
                          status: f.status,
                          meta: [
                            { label: 'Mã nhân viên', value: f.employeeCode },
                            { label: 'Kỳ lương', value: f.periodYm },
                            { label: 'Nhóm tính P3', value: f.p3Group },
                            { label: 'Diễn giải', value: f.calcBasisSummary },
                          ],
                          columns: [
                            { key: 'part', label: 'Khoản mục lương' },
                            { key: 'amount', label: 'Số tiền (VND)', align: 'right' },
                          ],
                          rows: [
                            { part: 'Lương vị trí (P1)', amount: formatDecimal(f.p1PositionSalary, { locale: i18n.language }) },
                            { part: 'Lương năng lực (P2)', amount: formatDecimal(f.p2CompetencySalary, { locale: i18n.language }) },
                            { part: 'Lương hiệu suất (P3)', amount: formatDecimal(f.p3PerformanceSalary, { locale: i18n.language }) },
                          ],
                          totals: [{ label: 'Tổng thu nhập 3P', value: `${formatDecimal(f.total3PSalary, { locale: i18n.language })} VND` }],
                          signatures: ['Người lập bảng lương', 'Nhân viên xác nhận', 'Giám đốc'],
                        })}>In phiếu</Button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>
      </div>
      <PrintVoucherModal voucher={printDoc} onClose={() => setPrintDoc(null)} />
    </DocumentFrame>
  );
}
