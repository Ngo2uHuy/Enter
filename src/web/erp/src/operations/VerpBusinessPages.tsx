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

interface ReservationItem {
  id: string; reservationNo: string; sourceKind: string; sourceRefNo: string; warehouseCode: string; itemCode: string;
  priorityLevel: number; requestedQty: string; reservedQty: string; shortageQty: string; status: string; version: number;
}
interface SubstituteItem {
  id: string; primaryItemCode: string; substituteItemCode: string; conversionRate: string; priorityOrder: number; isActive: boolean;
}
interface SnapshotItem {
  id: string; productionOrderNo: string; itemCode: string; generationNo: number; plannedQty: string; issuedQty: string;
  returnedQty: string; wipTransferExcludedQty: string; netConsumedQty: string; actualMaterialCost: string; unitCost: string; isStale: boolean;
}
interface QcBatchItem {
  id: string; batchNo: string; flowType: string; entryMode: string; itemCode: string; lotNo: string; aqlLevel: string;
  inspectedQty: string; passedQty: string; batchNonconformingQty: string; disposition: string; version: number;
}
interface OrderProgressItem {
  id: string; orderNo: string; lineNo: number; itemCode: string; priorityLevel: number;
  orderedQty: string; reservedQty: string; deliveredQty: string; invoicedQty: string; fulfillmentStatus: string;
}

const priorityLabel = (p: number) => (p === 3 ? 'P3 Khẩn cấp' : p === 2 ? 'P2 Ưu tiên' : 'P1 Bình thường');

export function MaterialReservationsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const resKey = useIdempotencyKey();
  const subKey = useIdempotencyKey();

  const [reservationNo, setReservationNo] = useState('RES-2026-01');
  const [sourceKind, setSourceKind] = useState('production_order');
  const [sourceRefNo, setSourceRefNo] = useState('LSX-001');
  const [warehouseCode, setWarehouseCode] = useState('KHO-1');
  const [itemCode, setItemCode] = useState('SKU-001');
  const [priorityLevel, setPriorityLevel] = useState(3);
  const [requestedQty, setRequestedQty] = useState('100');
  const [availableQty, setAvailableQty] = useState('70');

  const [subPrimary, setSubPrimary] = useState('SKU-001');
  const [subAlt, setSubAlt] = useState('SKU-002');
  const [subRate, setSubRate] = useState('1.25');

  const allowed = scope.can('inv.reservation.manage');
  const q = useQuery({
    queryKey: scope.key('verp', 'reservations'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: ReservationItem[] }>(`${base}/operations-practices/reservations`, { signal })).data.items,
    enabled: allowed,
  });
  const subQ = useQuery({
    queryKey: scope.key('verp', 'substitutes'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: SubstituteItem[] }>(`${base}/operations-practices/substitutes`, { signal })).data.items,
    enabled: scope.can('inv.substitute.manage'),
  });

  const createMut = useMutation({
    mutationFn: () => apiFetch(`${base}/operations-practices/reservations`, {
      method: 'POST',
      idempotencyKey: resKey.get(),
      body: { reservationNo, sourceKind, sourceRefNo, warehouseCode, itemCode, priorityLevel, requestedQty, availableQty, deliveryDueDate: null, expiresAt: null },
    }),
    onSuccess: () => { resKey.rotate(); void qc.invalidateQueries({ queryKey: scope.key('verp', 'reservations') }); },
  });

  const releaseMut = useMutation({
    mutationFn: (item: ReservationItem) => apiFetch(`${base}/operations-practices/reservations/${item.id}/release`, {
      method: 'POST',
      idempotencyKey: crypto.randomUUID(),
      ifMatch: `"${item.version}"`,
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('verp', 'reservations') }); },
  });

  const subMut = useMutation({
    mutationFn: () => apiFetch(`${base}/operations-practices/substitutes`, {
      method: 'POST',
      idempotencyKey: subKey.get(),
      body: { primaryItemCode: subPrimary, substituteItemCode: subAlt, conversionRate: subRate, priorityOrder: 1 },
    }),
    onSuccess: () => { subKey.rotate(); void qc.invalidateQueries({ queryKey: scope.key('verp', 'substitutes') }); },
  });

  if (!allowed) return <PermissionDeniedState />;

  return (
    <DocumentFrame title={t('verp.reservationsTitle')} status="active" subtitle={t('verp.reservationsDesc')}>
      <div className="space-y-6">
        <SectionCard title="Tạo phiếu giữ hàng / phân bổ tồn kho">
          <form onSubmit={(e) => { e.preventDefault(); createMut.mutate(); }} className="grid gap-3 sm:grid-cols-4">
            <FormField label="Số phiếu giữ hàng">
              <input className={inputCls} value={reservationNo} onChange={(e) => setReservationNo(e.target.value)} />
            </FormField>
            <FormField label="Nguồn chứng từ">
              <select className={inputCls} value={sourceKind} onChange={(e) => setSourceKind(e.target.value)}>
                <option value="production_order">Lệnh sản xuất</option>
                <option value="sales_order">Đơn bán hàng</option>
              </select>
            </FormField>
            <FormField label="Mã chứng từ nguồn">
              <input className={inputCls} value={sourceRefNo} onChange={(e) => setSourceRefNo(e.target.value)} />
            </FormField>
            <FormField label="Mã kho">
              <input className={inputCls} value={warehouseCode} onChange={(e) => setWarehouseCode(e.target.value)} />
            </FormField>
            <FormField label="Mã vật tư / SKU">
              <input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} />
            </FormField>
            <FormField label="Mức ưu tiên">
              <select className={inputCls} value={priorityLevel} onChange={(e) => setPriorityLevel(Number(e.target.value))}>
                <option value={3}>P3 Khẩn cấp</option>
                <option value={2}>P2 Ưu tiên</option>
                <option value={1}>P1 Bình thường</option>
              </select>
            </FormField>
            <FormField label="SL yêu cầu">
              <input className={inputCls} value={requestedQty} onChange={(e) => setRequestedQty(e.target.value)} />
            </FormField>
            <FormField label="SL tồn khả dụng">
              <input className={inputCls} value={availableQty} onChange={(e) => setAvailableQty(e.target.value)} />
            </FormField>
            <div className="sm:col-span-4 flex items-center gap-3">
              <Button type="submit" pending={createMut.isPending}>{t('verp.createReservation')}</Button>
              {createMut.isError && <span className="text-xs text-danger">{isApiError(createMut.error) ? createMut.error.message : 'Có lỗi xảy ra'}</span>}
            </div>
          </form>
        </SectionCard>

        <SectionCard title="Danh sách phiếu giữ hàng" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Số phiếu</th>
                    <th className={thCls}>Nguồn</th>
                    <th className={thCls}>Vật tư / Kho</th>
                    <th className={thCls}>Ưu tiên</th>
                    <th className={thRightCls}>SL yêu cầu</th>
                    <th className={thRightCls}>Đã giữ</th>
                    <th className={thRightCls}>Còn thiếu</th>
                    <th className={thCls}>Trạng thái</th>
                    <th className={thRightCls}>Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((r) => (
                    <tr key={r.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2.5 font-mono text-xs">{r.reservationNo}</td>
                      <td className="px-3 py-2.5">{r.sourceKind === 'production_order' ? 'LSX' : 'SO'}: {r.sourceRefNo}</td>
                      <td className="px-3 py-2.5">{r.itemCode} ({r.warehouseCode})</td>
                      <td className="px-3 py-2.5">{priorityLabel(r.priorityLevel)}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(r.requestedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(r.reservedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(r.shortageQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5"><StatusBadge status={r.status} /></td>
                      <td className="px-3 py-2.5 text-right">
                        {r.status !== 'released' && r.status !== 'fulfilled' && (
                          <Button variant="secondary" pending={releaseMut.isPending} onClick={() => releaseMut.mutate(r)}>{t('verp.release')}</Button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>

        {scope.can('inv.substitute.manage') && (
          <SectionCard title={t('verp.substitutesTitle')} count={subQ.data?.length ?? 0}>
            <div className="space-y-4">
              <form onSubmit={(e) => { e.preventDefault(); subMut.mutate(); }} className="grid gap-3 sm:grid-cols-4 items-end">
                <FormField label="Mã vật tư chính">
                  <input className={inputCls} value={subPrimary} onChange={(e) => setSubPrimary(e.target.value)} />
                </FormField>
                <FormField label="Mã vật tư thay thế">
                  <input className={inputCls} value={subAlt} onChange={(e) => setSubAlt(e.target.value)} />
                </FormField>
                <FormField label="Tỷ lệ quy đổi">
                  <input className={inputCls} value={subRate} onChange={(e) => setSubRate(e.target.value)} />
                </FormField>
                <div>
                  <Button type="submit" variant="secondary" pending={subMut.isPending}>{t('verp.addSubstitute')}</Button>
                </div>
              </form>
              {(subQ.data ?? []).length > 0 && (
                <div className={tableWrapCls}>
                  <table className="w-full text-sm">
                    <thead>
                      <tr className="border-b border-line">
                        <th className={thCls}>Vật tư chính</th>
                        <th className={thCls}>Vật tư thay thế</th>
                        <th className={thRightCls}>Tỷ lệ quy đổi</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-line">
                      {(subQ.data ?? []).map((s) => (
                        <tr key={s.id} className="hover:bg-muted/30 transition-colors">
                          <td className="px-3 py-2 font-mono text-xs">{s.primaryItemCode}</td>
                          <td className="px-3 py-2 font-mono text-xs">{s.substituteItemCode}</td>
                          <td className="px-3 py-2 text-right tabular-nums">× {formatDecimal(s.conversionRate, { locale: i18n.language })}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          </SectionCard>
        )}
      </div>
    </DocumentFrame>
  );
}

export function MaterialSnapshotsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();

  const [poNo, setPoNo] = useState('LSX-2026-01');
  const [itemCode, setItemCode] = useState('NVL-001');
  const [plannedQty, setPlannedQty] = useState('100');
  const [issuedQty, setIssuedQty] = useState('90');
  const [returnedQty, setReturnedQty] = useState('10');
  const [wipExcl, setWipExcl] = useState('15');
  const [actualCost, setActualCost] = useState('8000000');

  const allowed = scope.can('mfg.material_snapshot.manage');
  const q = useQuery({
    queryKey: scope.key('verp', 'snapshots'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: SnapshotItem[] }>(`${base}/operations-practices/material-snapshots`, { signal })).data.items,
    enabled: allowed,
  });

  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/operations-practices/material-snapshots`, {
      method: 'POST',
      idempotencyKey: key.get(),
      body: { productionOrderNo: poNo, itemCode, plannedQty, issuedQty, returnedQty, wipTransferExcludedQty: wipExcl, actualMaterialCost: actualCost, fallbackReceiptUnitCost: '95000' },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('verp', 'snapshots') }); },
  });

  if (!allowed) return <PermissionDeniedState />;

  return (
    <DocumentFrame title={t('verp.snapshotsTitle')} status="active" subtitle={t('verp.snapshotsDesc')}>
      <div className="space-y-6">
        <SectionCard title="Tính chốt tiêu hao nguyên vật liệu theo LSX">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-4 items-end">
            <FormField label="Lệnh sản xuất">
              <input className={inputCls} value={poNo} onChange={(e) => setPoNo(e.target.value)} />
            </FormField>
            <FormField label="Mã nguyên vật liệu">
              <input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} />
            </FormField>
            <FormField label="SL định mức">
              <input className={inputCls} value={plannedQty} onChange={(e) => setPlannedQty(e.target.value)} />
            </FormField>
            <FormField label="SL đã xuất">
              <input className={inputCls} value={issuedQty} onChange={(e) => setIssuedQty(e.target.value)} />
            </FormField>
            <FormField label="SL hoàn kho">
              <input className={inputCls} value={returnedQty} onChange={(e) => setReturnedQty(e.target.value)} />
            </FormField>
            <FormField label="Chuyển kho WIP (loại trừ)">
              <input className={inputCls} value={wipExcl} onChange={(e) => setWipExcl(e.target.value)} />
            </FormField>
            <FormField label="Chi phí thực tế (VND)">
              <input className={inputCls} value={actualCost} onChange={(e) => setActualCost(e.target.value)} />
            </FormField>
            <div>
              <Button type="submit" pending={mut.isPending}>{t('verp.computeSnapshot')}</Button>
            </div>
            {mut.isError && <p className="sm:col-span-4 text-xs text-danger">{isApiError(mut.error) ? mut.error.message : 'Có lỗi xảy ra'}</p>}
          </form>
        </SectionCard>

        <SectionCard title="Lịch sử chốt tiêu hao vật tư" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>LSX</th>
                    <th className={thCls}>Mã NVL</th>
                    <th className={thRightCls}>Lần chốt</th>
                    <th className={thRightCls}>Đã xuất</th>
                    <th className={thRightCls}>Hoàn kho</th>
                    <th className={thRightCls}>Loại trừ WIP</th>
                    <th className={thRightCls}>Tiêu hao thực</th>
                    <th className={thRightCls}>Đơn giá</th>
                    <th className={thCls}>Trạng thái</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((s) => (
                    <tr key={s.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2.5 font-mono text-xs">{s.productionOrderNo}</td>
                      <td className="px-3 py-2.5">{s.itemCode}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">#{s.generationNo}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(s.issuedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(s.returnedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(s.wipTransferExcludedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums font-medium">{formatDecimal(s.netConsumedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(s.unitCost, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5"><StatusBadge status={s.isStale ? 'pending' : 'active'} /></td>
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

export function QcInspectionBatchesPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();

  const [batchNo, setBatchNo] = useState('QC-2026-01');
  const [entryMode, setEntryMode] = useState('quantity_summary');
  const [itemCode, setItemCode] = useState('SKU-001');
  const [lotNo, setLotNo] = useState('LOT-01');
  const [inspectedQty, setInspectedQty] = useState('50');
  const [c1Pass, setC1Pass] = useState('48');
  const [c1Fail, setC1Fail] = useState('2');
  const [c2Pass, setC2Pass] = useState('45');
  const [c2Fail, setC2Fail] = useState('5');

  const allowed = scope.can('qms.batch.inspect');
  const q = useQuery({
    queryKey: scope.key('verp', 'qc-batches'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: QcBatchItem[] }>(`${base}/operations-practices/qc-batches`, { signal })).data.items,
    enabled: allowed,
  });

  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/operations-practices/qc-batches`, {
      method: 'POST',
      idempotencyKey: key.get(),
      body: {
        batchNo, flowType: 'production_process', entryMode, itemCode, lotNo, aqlLevel: 'G2', inspectedQty,
        criteria: [{ criterionCode: 'DIM-01', passedQty: c1Pass, failedQty: c1Fail }, { criterionCode: 'SURF-01', passedQty: c2Pass, failedQty: c2Fail }],
      },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('verp', 'qc-batches') }); },
  });

  if (!allowed) return <PermissionDeniedState />;

  return (
    <DocumentFrame title={t('verp.qcBatchesTitle')} status="active" subtitle={t('verp.qcBatchesDesc')}>
      <div className="space-y-6">
        <SectionCard title="Ghi nhận lô kiểm tra chất lượng (QC Batch)">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-4 items-end">
            <FormField label="Số lô QC">
              <input className={inputCls} value={batchNo} onChange={(e) => setBatchNo(e.target.value)} />
            </FormField>
            <FormField label="Chế độ nhập liệu">
              <select className={inputCls} value={entryMode} onChange={(e) => setEntryMode(e.target.value)}>
                <option value="quantity_summary">Tổng hợp số lượng</option>
                <option value="sample_detail">Chi tiết từng mẫu</option>
              </select>
            </FormField>
            <FormField label="Mã sản phẩm">
              <input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} />
            </FormField>
            <FormField label="Số lô (Lot)">
              <input className={inputCls} value={lotNo} onChange={(e) => setLotNo(e.target.value)} />
            </FormField>
            <FormField label="SL kiểm tra">
              <input className={inputCls} value={inspectedQty} onChange={(e) => setInspectedQty(e.target.value)} />
            </FormField>
            <FormField label="Tiêu chí 1 — Đạt">
              <input className={inputCls} value={c1Pass} onChange={(e) => setC1Pass(e.target.value)} />
            </FormField>
            <FormField label="Tiêu chí 1 — Lỗi">
              <input className={inputCls} value={c1Fail} onChange={(e) => setC1Fail(e.target.value)} />
            </FormField>
            <FormField label="Tiêu chí 2 — Đạt">
              <input className={inputCls} value={c2Pass} onChange={(e) => setC2Pass(e.target.value)} />
            </FormField>
            <FormField label="Tiêu chí 2 — Lỗi">
              <input className={inputCls} value={c2Fail} onChange={(e) => setC2Fail(e.target.value)} />
            </FormField>
            <div>
              <Button type="submit" pending={mut.isPending}>{t('verp.recordQcBatch')}</Button>
            </div>
            {mut.isError && <p className="sm:col-span-4 text-xs text-danger">{isApiError(mut.error) ? mut.error.message : 'Có lỗi xảy ra'}</p>}
          </form>
        </SectionCard>

        <SectionCard title="Danh sách lô kiểm tra QC" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Số lô QC</th>
                    <th className={thCls}>Chế độ</th>
                    <th className={thCls}>Sản phẩm / Lot</th>
                    <th className={thRightCls}>SL kiểm</th>
                    <th className={thRightCls}>Đạt (MIN)</th>
                    <th className={thRightCls}>Không đạt (MAX)</th>
                    <th className={thCls}>Kết luận xử lý</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((b) => (
                    <tr key={b.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2.5 font-mono text-xs">{b.batchNo}</td>
                      <td className="px-3 py-2.5">{b.entryMode === 'quantity_summary' ? 'Tổng hợp SL' : 'Chi tiết mẫu'}</td>
                      <td className="px-3 py-2.5">{b.itemCode} / {b.lotNo}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(b.inspectedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(b.passedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(b.batchNonconformingQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5"><StatusBadge status={b.disposition} /></td>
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

export function OrderPriorityProgressPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();

  const [orderNo, setOrderNo] = useState('SO-2026-01');
  const [itemCode, setItemCode] = useState('SKU-001');
  const [priorityLevel, setPriorityLevel] = useState(3);
  const [orderedQty, setOrderedQty] = useState('100');
  const [reservedQty, setReservedQty] = useState('60');
  const [deliveredQty, setDeliveredQty] = useState('40');
  const [invoicedQty, setInvoicedQty] = useState('40');

  const allowed = scope.can('sal.order_progress.manage');
  const q = useQuery({
    queryKey: scope.key('verp', 'order-progress'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: OrderProgressItem[] }>(`${base}/operations-practices/order-progress`, { signal })).data.items,
    enabled: allowed,
  });

  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/operations-practices/order-progress`, {
      method: 'POST',
      idempotencyKey: key.get(),
      body: { orderNo, lineNo: 1, itemCode, priorityLevel, orderedQty, reservedQty, deliveredQty, invoicedQty, deliveryDueDate: null },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('verp', 'order-progress') }); },
  });

  if (!allowed) return <PermissionDeniedState />;

  return (
    <DocumentFrame title={t('verp.orderProgressTitle')} status="active" subtitle={t('verp.orderProgressDesc')}>
      <div className="space-y-6">
        <SectionCard title="Cập nhật tiến độ & ưu tiên đơn hàng">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-4 items-end">
            <FormField label="Số đơn bán (SO)">
              <input className={inputCls} value={orderNo} onChange={(e) => setOrderNo(e.target.value)} />
            </FormField>
            <FormField label="Mã hàng hóa">
              <input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} />
            </FormField>
            <FormField label="Mức ưu tiên">
              <select className={inputCls} value={priorityLevel} onChange={(e) => setPriorityLevel(Number(e.target.value))}>
                <option value={3}>P3 Khẩn cấp</option>
                <option value={2}>P2 Ưu tiên</option>
                <option value={1}>P1 Bình thường</option>
              </select>
            </FormField>
            <FormField label="SL đặt hàng">
              <input className={inputCls} value={orderedQty} onChange={(e) => setOrderedQty(e.target.value)} />
            </FormField>
            <FormField label="SL giữ kho">
              <input className={inputCls} value={reservedQty} onChange={(e) => setReservedQty(e.target.value)} />
            </FormField>
            <FormField label="SL đã giao">
              <input className={inputCls} value={deliveredQty} onChange={(e) => setDeliveredQty(e.target.value)} />
            </FormField>
            <FormField label="SL xuất hóa đơn">
              <input className={inputCls} value={invoicedQty} onChange={(e) => setInvoicedQty(e.target.value)} />
            </FormField>
            <div>
              <Button type="submit" pending={mut.isPending}>{t('verp.saveProgress')}</Button>
            </div>
            {mut.isError && <p className="sm:col-span-4 text-xs text-danger">{isApiError(mut.error) ? mut.error.message : 'Có lỗi xảy ra'}</p>}
          </form>
        </SectionCard>

        <SectionCard title="Bảng theo dõi tiến độ thực hiện đơn hàng" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Đơn hàng</th>
                    <th className={thCls}>Mã hàng</th>
                    <th className={thCls}>Ưu tiên</th>
                    <th className={thRightCls}>SL đặt</th>
                    <th className={thRightCls}>Giữ kho</th>
                    <th className={thRightCls}>Đã giao</th>
                    <th className={thRightCls}>Hóa đơn</th>
                    <th className={thCls}>Trạng thái</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((o) => (
                    <tr key={o.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2.5 font-mono text-xs">{o.orderNo} #{o.lineNo}</td>
                      <td className="px-3 py-2.5">{o.itemCode}</td>
                      <td className="px-3 py-2.5">{priorityLabel(o.priorityLevel)}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(o.orderedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(o.reservedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(o.deliveredQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(o.invoicedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5"><StatusBadge status={o.fulfillmentStatus} /></td>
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
