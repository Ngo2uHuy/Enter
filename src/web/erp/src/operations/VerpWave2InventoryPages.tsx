import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Button, DocumentFrame, EmptyState, ErrorState, LoadingState, PermissionDeniedState, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { isApiError } from '../api/problem';
import { useIdempotencyKey } from '../api/idempotency';
import { useCompanyScope } from '../session/CompanyScope';
import { FormField, SectionCard, StatusBadge, inputCls, tableWrapCls, thCls, thRightCls } from './uiHelpers';

interface BomLine { componentItemCode: string; qtyPerBase: string; scrapRatePct: string; }
interface BomRec { id: string; bomCode: string; parentItemCode: string; versionNo: number; baseOutputQty: string; lines: BomLine[]; }
interface ExplodedLine { componentItemCode: string; netRequiredQty: string; }
interface StockReq { id: string; reqNo: string; reqKind: string; warehouseCode: string; itemCode: string; requestedQty: string; fulfilledQty: string; status: string; version: number; }
interface ZoneBin { id: string; warehouseCode: string; zoneCode: string; aisleCode: string; rackCode: string; binCode: string; maxCapacityQty: string; }
interface StockTake { id: string; takeNo: string; periodYm: string; warehouseCode: string; zoneCode: string; itemCode: string; bookQty: string; countedQty: string; varianceQty: string; status: string; version: number; }

export function ProductBomPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('inv.bom.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [bomCode, setBomCode] = useState('BOM-FG-001');
  const [parentItemCode, setParentItemCode] = useState('FG-001');
  const [compCode, setCompCode] = useState('RM-STEEL-01');
  const [qtyPerBase, setQtyPerBase] = useState('2.5');
  const [scrapPct, setScrapPct] = useState('3');
  const [explodeItem, setExplodeItem] = useState('FG-001');
  const [explodeQty, setExplodeQty] = useState('100');
  const [exploded, setExploded] = useState<ExplodedLine[]>([]);

  const q = useQuery({ queryKey: scope.key('w2', 'boms'), queryFn: async ({ signal }) => (await apiFetch<BomRec[]>(`${base}/inv-suite/boms`, { signal })).data, enabled: allowed });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/inv-suite/boms`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { bomCode, parentItemCode, baseOutputQty: '1', lines: [{ componentItemCode: compCode, qtyPerBase, scrapRatePct: scrapPct }] },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('w2', 'boms') }); },
  });
  const expMut = useMutation({
    mutationFn: async () => (await apiFetch<ExplodedLine[]>(`${base}/inv-suite/boms/explode?rootItemCode=${encodeURIComponent(explodeItem)}&targetQty=${encodeURIComponent(explodeQty)}`)).data,
    onSuccess: (data) => setExploded(data),
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('w2.bomTitle')} status="Đang hoạt động" subtitle={t('w2.bomDesc')}>
      <div className="space-y-5">
        <SectionCard title="Khai báo định mức vật tư (BOM)">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-3 lg:grid-cols-5">
            <FormField label="Mã BOM"><input className={inputCls} value={bomCode} onChange={(e) => setBomCode(e.target.value)} /></FormField>
            <FormField label="Mã thành phẩm (Cha)"><input className={inputCls} value={parentItemCode} onChange={(e) => setParentItemCode(e.target.value)} /></FormField>
            <FormField label="Mã vật tư (Con)"><input className={inputCls} value={compCode} onChange={(e) => setCompCode(e.target.value)} /></FormField>
            <FormField label="Định mức / 1 SP"><input className={inputCls} value={qtyPerBase} onChange={(e) => setQtyPerBase(e.target.value)} /></FormField>
            <FormField label="Tỷ lệ hao hụt (%)"><input className={inputCls} value={scrapPct} onChange={(e) => setScrapPct(e.target.value)} /></FormField>
            <div className="sm:col-span-3 lg:col-span-5 flex justify-end"><Button type="submit" pending={mut.isPending}>{t('w2.createBom')}</Button></div>
          </form>
        </SectionCard>

        <SectionCard title="Tính toán nổ BOM phẳng (Flat Explosion)" subtitle="Tự động nhân tỷ lệ hao hụt và phát hiện vòng lặp BOM đa cấp">
          <div className="flex flex-wrap items-end gap-3">
            <FormField label="Mã thành phẩm cần nổ" className="w-52"><input className={inputCls} value={explodeItem} onChange={(e) => setExplodeItem(e.target.value)} /></FormField>
            <FormField label="Sản lượng mục tiêu" className="w-40"><input className={inputCls} value={explodeQty} onChange={(e) => setExplodeQty(e.target.value)} /></FormField>
            <Button variant="secondary" pending={expMut.isPending} onClick={() => expMut.mutate()}>{t('w2.explodeBom')}</Button>
          </div>
          {exploded.length > 0 ? (
            <div className="mt-3 rounded-control border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-900">
              <span className="font-semibold">Kết quả nhu cầu vật tư: </span>
              {exploded.map((e) => `${e.componentItemCode}: ${formatDecimal(e.netRequiredQty, { locale: i18n.language })}`).join('  |  ')}
            </div>
          ) : null}
        </SectionCard>

        <SectionCard title="Danh mục BOM hiện hành" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Mã BOM</th><th className={thCls}>Thành phẩm (Cha)</th><th className={thCls}>Thành phần & hao hụt</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((b) => (
                    <tr key={b.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{b.bomCode}</td><td className="px-3 py-2 font-medium">{b.parentItemCode}</td><td className="px-3 py-2">{b.lines.map((l) => `${l.componentItemCode} × ${l.qtyPerBase} (+${l.scrapRatePct}%)`).join(', ')}</td></tr>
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

export function StockRequirementsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('inv.stock_req.manage');
  const canApprove = scope.can('inv.stock_req.approve');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [reqNo, setReqNo] = useState('YCK-2026-001');
  const [reqKind, setReqKind] = useState('outbound');
  const [warehouseCode, setWarehouseCode] = useState('WH-MAIN');
  const [itemCode, setItemCode] = useState('RM-STEEL-01');
  const [requestedQty, setRequestedQty] = useState('50');

  const q = useQuery({ queryKey: scope.key('w2', 'reqs'), queryFn: async ({ signal }) => (await apiFetch<StockReq[]>(`${base}/inv-suite/requirements`, { signal })).data, enabled: allowed });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/inv-suite/requirements`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { reqNo, reqKind, warehouseCode, itemCode, requestedQty },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('w2', 'reqs') }); },
  });
  const appMut = useMutation({
    mutationFn: (r: StockReq) => apiFetch(`${base}/inv-suite/requirements/${r.id}/approve`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${r.version}"`,
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('w2', 'reqs') }); },
  });
  const fulfillMut = useMutation({
    mutationFn: (r: StockReq) => apiFetch(`${base}/inv-suite/requirements/${r.id}/fulfill`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${r.version}"`,
      body: { addQty: r.requestedQty },
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('w2', 'reqs') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('w2.reqsTitle')} status="Đang hoạt động" subtitle={t('w2.reqsDesc')}>
      <div className="space-y-5">
        <SectionCard title="Lập phiếu yêu cầu nhập / xuất kho">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-3 lg:grid-cols-5">
            <FormField label="Số phiếu yêu cầu"><input className={inputCls} value={reqNo} onChange={(e) => setReqNo(e.target.value)} /></FormField>
            <FormField label="Loại phiếu">
              <select className={inputCls} value={reqKind} onChange={(e) => setReqKind(e.target.value)}>
                <option value="outbound">Yêu cầu xuất kho</option>
                <option value="inbound">Yêu cầu nhập kho</option>
              </select>
            </FormField>
            <FormField label="Mã kho"><input className={inputCls} value={warehouseCode} onChange={(e) => setWarehouseCode(e.target.value)} /></FormField>
            <FormField label="Mã vật tư / hàng hóa"><input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} /></FormField>
            <FormField label="Số lượng yêu cầu"><input className={inputCls} value={requestedQty} onChange={(e) => setRequestedQty(e.target.value)} /></FormField>
            <div className="sm:col-span-3 lg:col-span-5 flex justify-end"><Button type="submit" pending={mut.isPending}>{t('w2.createReq')}</Button></div>
          </form>
        </SectionCard>

        <SectionCard title="Danh sách phiếu yêu cầu kho" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Số phiếu</th><th className={thCls}>Loại</th><th className={thCls}>Kho</th><th className={thCls}>Mã hàng</th><th className={thRightCls}>Yêu cầu</th><th className={thRightCls}>Đã thực hiện</th><th className={thCls}>Trạng thái</th><th className={thRightCls}>Thao tác</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((r) => (
                    <tr key={r.id} className="hover:bg-muted/40">
                      <td className="px-3 py-2 font-mono text-xs">{r.reqNo}</td>
                      <td className="px-3 py-2"><StatusBadge status={r.reqKind} /></td>
                      <td className="px-3 py-2">{r.warehouseCode}</td>
                      <td className="px-3 py-2">{r.itemCode}</td>
                      <td className="px-3 py-2 text-right tabular-nums">{formatDecimal(r.requestedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2 text-right tabular-nums">{formatDecimal(r.fulfilledQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2"><StatusBadge status={r.status} /></td>
                      <td className="px-3 py-2 text-right">
                        <div className="inline-flex gap-1.5">
                          {canApprove && r.status === 'draft' ? <Button variant="secondary" pending={appMut.isPending} onClick={() => appMut.mutate(r)}>{t('w1.approve')}</Button> : null}
                          {r.status === 'approved' ? <Button variant="secondary" pending={fulfillMut.isPending} onClick={() => fulfillMut.mutate(r)}>Thực hiện đủ</Button> : null}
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
    </DocumentFrame>
  );
}

export function WarehouseLayoutPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('wms.layout.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [warehouseCode, setWarehouseCode] = useState('WH-MAIN');
  const [zoneCode, setZoneCode] = useState('Z-A');
  const [aisleCode, setAisleCode] = useState('A01');
  const [rackCode, setRackCode] = useState('R01');
  const [binCode, setBinCode] = useState('B01');
  const [maxCapacityQty, setMaxCapacityQty] = useState('500');

  const q = useQuery({ queryKey: scope.key('w2', 'layout'), queryFn: async ({ signal }) => (await apiFetch<ZoneBin[]>(`${base}/inv-suite/layout`, { signal })).data, enabled: allowed });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/inv-suite/layout`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { warehouseCode, zoneCode, aisleCode, rackCode, binCode, maxCapacityQty },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('w2', 'layout') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('w2.layoutTitle')} status="Đang hoạt động" subtitle={t('w2.layoutDesc')}>
      <div className="space-y-5">
        <SectionCard title="Khai báo ô vị trí kho (Zone / Aisle / Rack / Bin)">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-3 lg:grid-cols-6">
            <FormField label="Mã kho"><input className={inputCls} value={warehouseCode} onChange={(e) => setWarehouseCode(e.target.value)} /></FormField>
            <FormField label="Khu (Zone)"><input className={inputCls} value={zoneCode} onChange={(e) => setZoneCode(e.target.value)} /></FormField>
            <FormField label="Lối đi (Aisle)"><input className={inputCls} value={aisleCode} onChange={(e) => setAisleCode(e.target.value)} /></FormField>
            <FormField label="Kệ (Rack)"><input className={inputCls} value={rackCode} onChange={(e) => setRackCode(e.target.value)} /></FormField>
            <FormField label="Ô (Bin)"><input className={inputCls} value={binCode} onChange={(e) => setBinCode(e.target.value)} /></FormField>
            <FormField label="Sức chứa tối đa"><input className={inputCls} value={maxCapacityQty} onChange={(e) => setMaxCapacityQty(e.target.value)} /></FormField>
            <div className="sm:col-span-3 lg:col-span-6 flex justify-end"><Button type="submit" pending={mut.isPending}>{t('w2.addBin')}</Button></div>
          </form>
        </SectionCard>
        <SectionCard title="Danh sách vị trí kho" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Kho</th><th className={thCls}>Đường dẫn vị trí (Zone / Aisle / Rack / Bin)</th><th className={thRightCls}>Sức chứa tối đa</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((z) => (
                    <tr key={z.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-medium">{z.warehouseCode}</td><td className="px-3 py-2 font-mono text-xs">{z.zoneCode} / {z.aisleCode} / {z.rackCode} / {z.binCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(z.maxCapacityQty, { locale: i18n.language })}</td></tr>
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

export function StockTakeConfirmPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('inv.stock_take.confirm');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [takeNo, setTakeNo] = useState('KK-2026-12-01');
  const [periodYm, setPeriodYm] = useState('2026-12');
  const [warehouseCode, setWarehouseCode] = useState('WH-MAIN');
  const [zoneCode, setZoneCode] = useState('Z-A');
  const [itemCode, setItemCode] = useState('RM-STEEL-01');
  const [bookQty, setBookQty] = useState('120');
  const [countedQty, setCountedQty] = useState('118');

  const q = useQuery({ queryKey: scope.key('w2', 'stock-takes'), queryFn: async ({ signal }) => (await apiFetch<StockTake[]>(`${base}/inv-suite/stock-takes`, { signal })).data, enabled: allowed });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/inv-suite/stock-takes`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { takeNo, periodYm, warehouseCode, zoneCode, itemCode, bookQty, countedQty },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('w2', 'stock-takes') }); },
  });
  const confMut = useMutation({
    mutationFn: (s: StockTake) => apiFetch(`${base}/inv-suite/stock-takes/${s.id}/confirm`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${s.version}"`,
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('w2', 'stock-takes') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('w2.stockTakeTitle')} status="Đang hoạt động" subtitle={t('w2.stockTakeDesc')}>
      <div className="space-y-5">
        <SectionCard title="Ghi nhận kết quả kiểm kê theo khu vực">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-4">
            <FormField label="Số phiếu kiểm kê"><input className={inputCls} value={takeNo} onChange={(e) => setTakeNo(e.target.value)} /></FormField>
            <FormField label="Kỳ kiểm kê (YYYY-MM)"><input className={inputCls} value={periodYm} onChange={(e) => setPeriodYm(e.target.value)} /></FormField>
            <FormField label="Mã kho"><input className={inputCls} value={warehouseCode} onChange={(e) => setWarehouseCode(e.target.value)} /></FormField>
            <FormField label="Khu vực (Zone)"><input className={inputCls} value={zoneCode} onChange={(e) => setZoneCode(e.target.value)} /></FormField>
            <FormField label="Mã vật tư"><input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} /></FormField>
            <FormField label="Tồn sổ sách"><input className={inputCls} value={bookQty} onChange={(e) => setBookQty(e.target.value)} /></FormField>
            <FormField label="Tồn đếm thực tế"><input className={inputCls} value={countedQty} onChange={(e) => setCountedQty(e.target.value)} /></FormField>
            <div className="flex items-end"><Button type="submit" pending={mut.isPending}>{t('w2.submitCount')}</Button></div>
          </form>
        </SectionCard>
        <SectionCard title="Danh sách phiếu kiểm kê & xác nhận kế toán" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Số phiếu</th><th className={thCls}>Khu / Mã hàng</th><th className={thRightCls}>Sổ sách</th><th className={thRightCls}>Thực đếm</th><th className={thRightCls}>Chênh lệch</th><th className={thCls}>Trạng thái</th><th className={thRightCls}>Thao tác</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((s) => (
                    <tr key={s.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{s.takeNo}</td><td className="px-3 py-2">{s.zoneCode} / {s.itemCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(s.bookQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(s.countedQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right font-semibold tabular-nums">{formatDecimal(s.varianceQty, { locale: i18n.language })}</td><td className="px-3 py-2"><StatusBadge status={s.status} /></td><td className="px-3 py-2 text-right">{s.status === 'submitted' ? <Button variant="secondary" pending={confMut.isPending} onClick={() => confMut.mutate(s)}>{t('w2.confirmAccounting')}</Button> : null}</td></tr>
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
