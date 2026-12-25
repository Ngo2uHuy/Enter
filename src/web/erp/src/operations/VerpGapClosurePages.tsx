import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, EmptyState, ErrorState, LoadingState, PermissionDeniedState, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { isApiError } from '../api/problem';
import { useCompanyScope } from '../session/CompanyScope';
import { FormField, SectionCard, StatusBadge, inputCls, tableWrapCls, thCls, thRightCls } from './uiHelpers';

interface MoldDto { id: string; moldCode: string; moldName: string; workStepCode: string; cavityCount: number; cycleTimeSeconds: string; shotCount: number; maxShotCount: number; status: string; version: number; }
interface SemiDto { id: string; semiCode: string; semiName: string; parentItemCode: string; workStepCode: string; lossRatePct: string; isActive: boolean; version: number; }
interface MonthPlanDto { id: string; planCode: string; periodYm: string; itemCode: string; targetQty: string; completedQty: string; status: string; version: number; }
interface TurnShiftDto { id: string; scheduleDate: string; shiftCode: string; lineCode: string; workStepCode: string; plannedQty: string; version: number; }
interface OutsourceTrackDto { id: string; trackNo: string; outsourceReqNo: string; supplierCode: string; itemCode: string; issuedMaterialQty: string; receivedOutputQty: string; scrapQty: string; status: string; version: number; }
interface PurityDto { id: string; calcNo: string; itemCode: string; lotNo: string; rawQty: string; standardPurityPct: string; actualPurityPct: string; adjustedQty: string; version: number; }
interface PropertyDto { id: string; propertyCode: string; propertyName: string; dataType: string; unitLabel: string | null; isActive: boolean; version: number; }
interface RotationDto { id: string; periodYm: string; warehouseCode: string; itemCode: string; avgInventoryValue: string; cogsPeriodValue: string; turnoverRatio: string; daysOnHand: string; version: number; }
interface MaterialCalcDto { id: string; calcNo: string; periodYm: string; itemCode: string; grossRequiredQty: string; onHandQty: string; onOrderQty: string; netPurchaseQty: string; version: number; }
interface SupplierPriceDto { id: string; supplierCode: string; itemCode: string; uomCode: string; minQty: string; unitPrice: string; currencyCode: string; validFrom: string; validTo: string | null; isActive: boolean; version: number; }
interface SymbolDto { id: string; symbolCode: string; symbolName: string; symbolKind: string; workUnitFactor: string; isPaid: boolean; version: number; }
interface DeptCalDto { id: string; departmentCode: string; calendarDate: string; dayKind: string; shiftCode: string | null; note: string | null; version: number; }
interface BarcodeDto { id: string; configCode: string; standardKind: string; prefix: string; patternTemplate: string; isActive: boolean; version: number; }
interface NotifyDto { id: string; title: string; body: string; severity: string; refRoute: string | null; isRead: boolean; createdAt: string; version: number; }
interface GuideDto { id: string; guideCode: string; moduleCode: string; title: string; contentMd: string; isPublished: boolean; version: number; }

export function MfgMoldsMonthPlanPage() {
  const { i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);

  const [moldCode, setMoldCode] = useState('KHUON-01');
  const [moldName, setMoldName] = useState('Khuôn ép vỏ nhựa A1');
  const [workStepCode, setWorkStepCode] = useState('INJ');
  const [cavityCount, setCavityCount] = useState('4');
  const [cycleSec, setCycleSec] = useState('18.5');
  const [shotCount, setShotCount] = useState('12000');
  const [maxShotCount, setMaxShotCount] = useState('100000');

  const [semiCode, setSemiCode] = useState('BTP-VO-01');
  const [semiName, setSemiName] = useState('Bán thành phẩm vỏ thô');
  const [parentItem, setParentItem] = useState('TP-001');
  const [lossPct, setLossPct] = useState('2.5');

  const [planCode, setPlanCode] = useState('KHT-2026-12-01');
  const [periodYm, setPeriodYm] = useState('2026-12');
  const [targetQty, setTargetQty] = useState('5000');

  const [schedDate, setSchedDate] = useState('2026-12-23');
  const [shiftCode, setShiftCode] = useState('CA-1');
  const [lineCode, setLineCode] = useState('LINE-A');
  const [plannedQty, setPlannedQty] = useState('400');

  const [trackNo, setTrackNo] = useState('TDGC-001');
  const [outReqNo, setOutReqNo] = useState('GC-001');
  const [supCode, setSupCode] = useState('NCC-GC01');
  const [issuedQty, setIssuedQty] = useState('200');
  const [recvQty, setRecvQty] = useState('192');
  const [scrapQty, setScrapQty] = useState('8');

  const canMold = scope.can('mfg.mold_semi.manage');
  const canPlan = scope.can('mfg.month_plan_shift.manage');
  const canTrack = scope.can('mfg.outsource_track.manage');

  const moldsQ = useQuery({ queryKey: scope.key('vg', 'molds'), queryFn: async ({ signal }) => (await apiFetch<MoldDto[]>(`${base}/verp-gap/mfg/molds`, { signal })).data, enabled: canMold });
  const semisQ = useQuery({ queryKey: scope.key('vg', 'semis'), queryFn: async ({ signal }) => (await apiFetch<SemiDto[]>(`${base}/verp-gap/mfg/semis`, { signal })).data, enabled: canMold });
  const plansQ = useQuery({ queryKey: scope.key('vg', 'mplans'), queryFn: async ({ signal }) => (await apiFetch<MonthPlanDto[]>(`${base}/verp-gap/mfg/month-plans`, { signal })).data, enabled: canPlan });
  const shiftsQ = useQuery({ queryKey: scope.key('vg', 'tshifts'), queryFn: async ({ signal }) => (await apiFetch<TurnShiftDto[]>(`${base}/verp-gap/mfg/turn-shifts`, { signal })).data, enabled: canPlan });
  const tracksQ = useQuery({ queryKey: scope.key('vg', 'otracks'), queryFn: async ({ signal }) => (await apiFetch<OutsourceTrackDto[]>(`${base}/verp-gap/mfg/outsource-tracks`, { signal })).data, enabled: canTrack });

  const moldMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/mfg/molds`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(),
      body: { moldCode, moldName, workStepCode, cavityCount: parseInt(cavityCount, 10) || 1, cycleTimeSeconds: cycleSec, shotCount: parseInt(shotCount, 10) || 0, maxShotCount: parseInt(maxShotCount, 10) || 100000 },
    }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'molds') }),
  });
  const semiMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/mfg/semis`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { semiCode, semiName, parentItemCode: parentItem, workStepCode, lossRatePct: lossPct } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'semis') }),
  });
  const planMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/mfg/month-plans`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { planCode, periodYm, itemCode: parentItem, targetQty } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'mplans') }),
  });
  const shiftMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/mfg/turn-shifts`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { scheduleDate: schedDate, shiftCode, lineCode, workStepCode, plannedQty } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'tshifts') }),
  });
  const trackMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/mfg/outsource-tracks`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { trackNo, outsourceReqNo: outReqNo, supplierCode: supCode, itemCode: parentItem, issuedMaterialQty: issuedQty, receivedOutputQty: recvQty, scrapQty } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'otracks') }),
  });

  if (!canMold && !canPlan && !canTrack) return <PermissionDeniedState />;

  return (
    <DocumentFrame title="Khuôn mẫu, Bán thành phẩm, Kế hoạch tháng & Theo dõi gia công" status="active" subtitle="Bổ sung đầy đủ quản lý khuôn mẫu, bán thành phẩm theo công đoạn, kế hoạch tháng, lịch xoay ca và đối soát gia công ngoài">
      <div className="space-y-6">
        {canMold && (
          <SectionCard title="Khuôn mẫu sản xuất & cảnh báo lượt dập" count={moldsQ.data?.length ?? 0}>
            <form onSubmit={(e) => { e.preventDefault(); moldMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4 items-end">
              <FormField label="Mã khuôn"><input className={inputCls} value={moldCode} onChange={(e) => setMoldCode(e.target.value)} /></FormField>
              <FormField label="Tên khuôn"><input className={inputCls} value={moldName} onChange={(e) => setMoldName(e.target.value)} /></FormField>
              <FormField label="Công đoạn"><input className={inputCls} value={workStepCode} onChange={(e) => setWorkStepCode(e.target.value)} /></FormField>
              <FormField label="Số hốc (Cavity)"><input className={inputCls} value={cavityCount} onChange={(e) => setCavityCount(e.target.value)} /></FormField>
              <FormField label="Chu kỳ (giây)"><input className={inputCls} value={cycleSec} onChange={(e) => setCycleSec(e.target.value)} /></FormField>
              <FormField label="Số lần đã dùng"><input className={inputCls} value={shotCount} onChange={(e) => setShotCount(e.target.value)} /></FormField>
              <FormField label="Giới hạn bảo trì"><input className={inputCls} value={maxShotCount} onChange={(e) => setMaxShotCount(e.target.value)} /></FormField>
              <div><Button type="submit" pending={moldMut.isPending}>Lưu khuôn mẫu</Button></div>
            </form>
            {(moldsQ.data ?? []).length > 0 && (
              <div className={tableWrapCls}>
                <table className="w-full text-sm">
                  <thead><tr className="border-b border-line"><th className={thCls}>Mã khuôn</th><th className={thCls}>Tên khuôn</th><th className={thCls}>Công đoạn</th><th className={thRightCls}>Cavity</th><th className={thRightCls}>Lượt dập / Tối đa</th><th className={thCls}>Trạng thái</th></tr></thead>
                  <tbody className="divide-y divide-line">
                    {(moldsQ.data ?? []).map((m) => (
                      <tr key={m.id} className="hover:bg-muted/30"><td className="px-3 py-2 font-mono text-xs">{m.moldCode}</td><td className="px-3 py-2">{m.moldName}</td><td className="px-3 py-2">{m.workStepCode}</td><td className="px-3 py-2 text-right tabular-nums">{m.cavityCount}</td><td className="px-3 py-2 text-right tabular-nums">{m.shotCount} / {m.maxShotCount}</td><td className="px-3 py-2"><StatusBadge status={m.status} /></td></tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </SectionCard>
        )}

        {canMold && (
          <SectionCard title="Bán thành phẩm theo công đoạn" count={semisQ.data?.length ?? 0}>
            <form onSubmit={(e) => { e.preventDefault(); semiMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-5 items-end">
              <FormField label="Mã BTP"><input className={inputCls} value={semiCode} onChange={(e) => setSemiCode(e.target.value)} /></FormField>
              <FormField label="Tên BTP"><input className={inputCls} value={semiName} onChange={(e) => setSemiName(e.target.value)} /></FormField>
              <FormField label="Thành phẩm cha"><input className={inputCls} value={parentItem} onChange={(e) => setParentItem(e.target.value)} /></FormField>
              <FormField label="Hao hụt (%)"><input className={inputCls} value={lossPct} onChange={(e) => setLossPct(e.target.value)} /></FormField>
              <div><Button type="submit" variant="secondary" pending={semiMut.isPending}>Thêm BTP</Button></div>
            </form>
            {(semisQ.data ?? []).length > 0 && (
              <div className={tableWrapCls}>
                <table className="w-full text-sm">
                  <thead><tr className="border-b border-line"><th className={thCls}>Mã BTP</th><th className={thCls}>Tên bán thành phẩm</th><th className={thCls}>Thành phẩm cha</th><th className={thCls}>Công đoạn</th><th className={thRightCls}>Hao hụt (%)</th></tr></thead>
                  <tbody className="divide-y divide-line">
                    {(semisQ.data ?? []).map((s) => (
                      <tr key={s.id} className="hover:bg-muted/30"><td className="px-3 py-2 font-mono text-xs">{s.semiCode}</td><td className="px-3 py-2">{s.semiName}</td><td className="px-3 py-2">{s.parentItemCode}</td><td className="px-3 py-2">{s.workStepCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(s.lossRatePct, { locale: i18n.language })}%</td></tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </SectionCard>
        )}

        {canPlan && (
          <SectionCard title="Kế hoạch sản xuất tháng & Lịch xoay ca" count={(plansQ.data?.length ?? 0) + (shiftsQ.data?.length ?? 0)}>
            <div className="space-y-4">
              <form onSubmit={(e) => { e.preventDefault(); planMut.mutate(); }} className="grid gap-3 sm:grid-cols-4 items-end">
                <FormField label="Mã kế hoạch tháng"><input className={inputCls} value={planCode} onChange={(e) => setPlanCode(e.target.value)} /></FormField>
                <FormField label="Kỳ (YYYY-MM)"><input className={inputCls} value={periodYm} onChange={(e) => setPeriodYm(e.target.value)} /></FormField>
                <FormField label="Sản lượng mục tiêu"><input className={inputCls} value={targetQty} onChange={(e) => setTargetQty(e.target.value)} /></FormField>
                <div><Button type="submit" pending={planMut.isPending}>Tạo kế hoạch tháng</Button></div>
              </form>
              <form onSubmit={(e) => { e.preventDefault(); shiftMut.mutate(); }} className="grid gap-3 sm:grid-cols-5 items-end">
                <FormField label="Ngày xoay ca"><input className={inputCls} value={schedDate} onChange={(e) => setSchedDate(e.target.value)} /></FormField>
                <FormField label="Ca"><input className={inputCls} value={shiftCode} onChange={(e) => setShiftCode(e.target.value)} /></FormField>
                <FormField label="Dây chuyền"><input className={inputCls} value={lineCode} onChange={(e) => setLineCode(e.target.value)} /></FormField>
                <FormField label="SL phân bổ"><input className={inputCls} value={plannedQty} onChange={(e) => setPlannedQty(e.target.value)} /></FormField>
                <div><Button type="submit" variant="secondary" pending={shiftMut.isPending}>Phân bổ ca</Button></div>
              </form>
              {(plansQ.data ?? []).length > 0 && (
                <div className={tableWrapCls}>
                  <table className="w-full text-sm">
                    <thead><tr className="border-b border-line"><th className={thCls}>Kế hoạch</th><th className={thCls}>Kỳ</th><th className={thCls}>Sản phẩm</th><th className={thRightCls}>Mục tiêu</th><th className={thCls}>Trạng thái</th></tr></thead>
                    <tbody className="divide-y divide-line">
                      {(plansQ.data ?? []).map((p) => (
                        <tr key={p.id}><td className="px-3 py-2 font-mono text-xs">{p.planCode}</td><td className="px-3 py-2">{p.periodYm}</td><td className="px-3 py-2">{p.itemCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(p.targetQty, { locale: i18n.language })}</td><td className="px-3 py-2"><StatusBadge status={p.status} /></td></tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          </SectionCard>
        )}

        {canTrack && (
          <SectionCard title="Theo dõi xuất NVL & nhận hàng gia công ngoài" count={tracksQ.data?.length ?? 0}>
            <form onSubmit={(e) => { e.preventDefault(); trackMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4 items-end">
              <FormField label="Số phiếu theo dõi"><input className={inputCls} value={trackNo} onChange={(e) => setTrackNo(e.target.value)} /></FormField>
              <FormField label="Phiếu yêu cầu GC"><input className={inputCls} value={outReqNo} onChange={(e) => setOutReqNo(e.target.value)} /></FormField>
              <FormField label="NCC gia công"><input className={inputCls} value={supCode} onChange={(e) => setSupCode(e.target.value)} /></FormField>
              <FormField label="SL xuất NVL"><input className={inputCls} value={issuedQty} onChange={(e) => setIssuedQty(e.target.value)} /></FormField>
              <FormField label="SL nhận về"><input className={inputCls} value={recvQty} onChange={(e) => setRecvQty(e.target.value)} /></FormField>
              <FormField label="SL hao hụt"><input className={inputCls} value={scrapQty} onChange={(e) => setScrapQty(e.target.value)} /></FormField>
              <div><Button type="submit" pending={trackMut.isPending}>Ghi nhận đối soát</Button></div>
            </form>
            {(tracksQ.data ?? []).length > 0 && (
              <div className={tableWrapCls}>
                <table className="w-full text-sm">
                  <thead><tr className="border-b border-line"><th className={thCls}>Số phiếu</th><th className={thCls}>NCC</th><th className={thRightCls}>Xuất NVL</th><th className={thRightCls}>Nhận về</th><th className={thRightCls}>Hao hụt</th><th className={thCls}>Trạng thái</th></tr></thead>
                  <tbody className="divide-y divide-line">
                    {(tracksQ.data ?? []).map((t) => (
                      <tr key={t.id}><td className="px-3 py-2 font-mono text-xs">{t.trackNo}</td><td className="px-3 py-2">{t.supplierCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(t.issuedMaterialQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(t.receivedOutputQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(t.scrapQty, { locale: i18n.language })}</td><td className="px-3 py-2"><StatusBadge status={t.status} /></td></tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </SectionCard>
        )}
      </div>
    </DocumentFrame>
  );
}

export function InvPurityRotationPage() {
  const { i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const allowed = scope.can('inv.purity_rotation.manage');

  const [calcNo, setCalcNo] = useState('HL-2026-01');
  const [itemCode, setItemCode] = useState('CHEM-001');
  const [lotNo, setLotNo] = useState('LOT-A1');
  const [rawQty, setRawQty] = useState('1000');
  const [stdPct, setStdPct] = useState('98');
  const [actPct, setActPct] = useState('93.1');

  const [propCode, setPropCode] = useState('COLOR');
  const [propName, setPropName] = useState('Màu sắc tiêu chuẩn');
  const [propType, setPropType] = useState('text');

  const [rotPeriod, setRotPeriod] = useState('2026-12');
  const [rotWh, setRotWh] = useState('KHO-1');
  const [avgVal, setAvgVal] = useState('50000000');
  const [cogsVal, setCogsVal] = useState('150000000');

  const purQ = useQuery({ queryKey: scope.key('vg', 'purity'), queryFn: async ({ signal }) => (await apiFetch<PurityDto[]>(`${base}/verp-gap/inv/purity-calcs`, { signal })).data, enabled: allowed });
  const propQ = useQuery({ queryKey: scope.key('vg', 'props'), queryFn: async ({ signal }) => (await apiFetch<PropertyDto[]>(`${base}/verp-gap/inv/properties`, { signal })).data, enabled: allowed });
  const rotQ = useQuery({ queryKey: scope.key('vg', 'rot'), queryFn: async ({ signal }) => (await apiFetch<RotationDto[]>(`${base}/verp-gap/inv/rotations`, { signal })).data, enabled: allowed });

  const purMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/inv/purity-calcs`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { calcNo, itemCode, lotNo, rawQty, standardPurityPct: stdPct, actualPurityPct: actPct } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'purity') }),
  });
  const propMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/inv/properties`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { propertyCode: propCode, propertyName: propName, dataType: propType, unitLabel: null } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'props') }),
  });
  const rotMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/inv/rotations`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { periodYm: rotPeriod, warehouseCode: rotWh, itemCode, avgInventoryValue: avgVal, cogsPeriodValue: cogsVal } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'rot') }),
  });

  if (!allowed) return <PermissionDeniedState />;

  return (
    <DocumentFrame title="Hàm lượng tinh khiết, Thuộc tính hàng hóa & Vòng quay tồn kho" status="active" subtitle="Quy đổi số lượng theo độ tinh khiết thực tế, quản lý thuộc tính kỹ thuật SKU và tính chỉ số vòng quay tồn kho (DOH)">
      <div className="space-y-6">
        <SectionCard title="Bảng tính quy đổi hàm lượng / độ tinh khiết" count={purQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); purMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4 items-end">
            <FormField label="Số phiếu"><input className={inputCls} value={calcNo} onChange={(e) => setCalcNo(e.target.value)} /></FormField>
            <FormField label="Mã vật tư"><input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} /></FormField>
            <FormField label="Số lô"><input className={inputCls} value={lotNo} onChange={(e) => setLotNo(e.target.value)} /></FormField>
            <FormField label="SL gốc"><input className={inputCls} value={rawQty} onChange={(e) => setRawQty(e.target.value)} /></FormField>
            <FormField label="Hàm lượng chuẩn (%)"><input className={inputCls} value={stdPct} onChange={(e) => setStdPct(e.target.value)} /></FormField>
            <FormField label="Hàm lượng thực tế (%)"><input className={inputCls} value={actPct} onChange={(e) => setActPct(e.target.value)} /></FormField>
            <div><Button type="submit" pending={purMut.isPending}>Tính SL quy đổi</Button></div>
          </form>
          {(purQ.data ?? []).length > 0 && (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Số phiếu</th><th className={thCls}>Vật tư / Lô</th><th className={thRightCls}>SL gốc</th><th className={thRightCls}>Chuẩn / Thực tế</th><th className={thRightCls}>SL quy đổi chuẩn</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {(purQ.data ?? []).map((x) => (
                    <tr key={x.id}><td className="px-3 py-2 font-mono text-xs">{x.calcNo}</td><td className="px-3 py-2">{x.itemCode} / {x.lotNo}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(x.rawQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums">{x.standardPurityPct}% / {x.actualPurityPct}%</td><td className="px-3 py-2 text-right tabular-nums font-semibold">{formatDecimal(x.adjustedQty, { locale: i18n.language })}</td></tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>

        <SectionCard title="Phân tích vòng quay tồn kho & Số ngày tồn (DOH)" count={rotQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); rotMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-5 items-end">
            <FormField label="Kỳ (YYYY-MM)"><input className={inputCls} value={rotPeriod} onChange={(e) => setRotPeriod(e.target.value)} /></FormField>
            <FormField label="Mã kho"><input className={inputCls} value={rotWh} onChange={(e) => setRotWh(e.target.value)} /></FormField>
            <FormField label="Tồn bình quân (VND)"><input className={inputCls} value={avgVal} onChange={(e) => setAvgVal(e.target.value)} /></FormField>
            <FormField label="Giá vốn xuất kỳ (VND)"><input className={inputCls} value={cogsVal} onChange={(e) => setCogsVal(e.target.value)} /></FormField>
            <div><Button type="submit" pending={rotMut.isPending}>Tính vòng quay</Button></div>
          </form>
          {(rotQ.data ?? []).length > 0 && (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Kỳ / Kho</th><th className={thCls}>Mã hàng</th><th className={thRightCls}>Tồn BQ</th><th className={thRightCls}>Giá vốn kỳ</th><th className={thRightCls}>Vòng quay</th><th className={thRightCls}>Số ngày tồn (DOH)</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {(rotQ.data ?? []).map((r) => (
                    <tr key={r.id}><td className="px-3 py-2">{r.periodYm} / {r.warehouseCode}</td><td className="px-3 py-2">{r.itemCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(r.avgInventoryValue, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(r.cogsPeriodValue, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums font-semibold">{formatDecimal(r.turnoverRatio, { locale: i18n.language })}x</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(r.daysOnHand, { locale: i18n.language })} ngày</td></tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>

        <SectionCard title="Thuộc tính kỹ thuật hàng hóa" count={propQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); propMut.mutate(); }} className="mb-3 grid gap-3 sm:grid-cols-4 items-end">
            <FormField label="Mã thuộc tính"><input className={inputCls} value={propCode} onChange={(e) => setPropCode(e.target.value)} /></FormField>
            <FormField label="Tên thuộc tính"><input className={inputCls} value={propName} onChange={(e) => setPropName(e.target.value)} /></FormField>
            <FormField label="Kiểu dữ liệu">
              <select className={inputCls} value={propType} onChange={(e) => setPropType(e.target.value)}>
                <option value="text">Văn bản</option><option value="numeric">Số học</option><option value="boolean">Có / Không</option><option value="enum">Danh mục chọn</option>
              </select>
            </FormField>
            <div><Button type="submit" variant="secondary" pending={propMut.isPending}>Thêm thuộc tính</Button></div>
          </form>
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}

export function PurMaterialCalcPricingPage() {
  const { i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const allowed = scope.can('pur.material_calc_pricing.manage');

  const [calcNo, setCalcNo] = useState('MRP-2026-12-01');
  const [periodYm, setPeriodYm] = useState('2026-12');
  const [itemCode, setItemCode] = useState('NVL-001');
  const [grossQty, setGrossQty] = useState('1000');
  const [onHand, setOnHand] = useState('320');
  const [onOrder, setOnOrder] = useState('150');

  const [supCode, setSupCode] = useState('NCC-01');
  const [uomCode, setUomCode] = useState('KG');
  const [minQty, setMinQty] = useState('100');
  const [unitPrice, setUnitPrice] = useState('45000');
  const [validFrom, setValidFrom] = useState('2026-01-01');

  const calcQ = useQuery({ queryKey: scope.key('vg', 'mcalc'), queryFn: async ({ signal }) => (await apiFetch<MaterialCalcDto[]>(`${base}/verp-gap/pur/material-calcs`, { signal })).data, enabled: allowed });
  const priceQ = useQuery({ queryKey: scope.key('vg', 'sprice'), queryFn: async ({ signal }) => (await apiFetch<SupplierPriceDto[]>(`${base}/verp-gap/pur/supplier-prices`, { signal })).data, enabled: allowed });

  const calcMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/pur/material-calcs`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { calcNo, periodYm, itemCode, grossRequiredQty: grossQty, onHandQty: onHand, onOrderQty: onOrder } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'mcalc') }),
  });
  const priceMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/pur/supplier-prices`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { supplierCode: supCode, itemCode, uomCode, minQty, unitPrice, currencyCode: 'VND', validFrom, validTo: null } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'sprice') }),
  });

  if (!allowed) return <PermissionDeniedState />;

  return (
    <DocumentFrame title="Tính nhu cầu vật tư (MRP) & Bảng giá nhà cung cấp" status="active" subtitle="Tính toán nhu cầu mua ròng từ tổng nhu cầu trừ tồn kho & đang đặt hàng; quản lý bảng giá chào NCC theo hiệu lực">
      <div className="space-y-6">
        <SectionCard title="Bảng tính nhu cầu mua vật tư ròng (MRP Material Calc)" count={calcQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); calcMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4 items-end">
            <FormField label="Mã phiên tính"><input className={inputCls} value={calcNo} onChange={(e) => setCalcNo(e.target.value)} /></FormField>
            <FormField label="Kỳ (YYYY-MM)"><input className={inputCls} value={periodYm} onChange={(e) => setPeriodYm(e.target.value)} /></FormField>
            <FormField label="Mã vật tư"><input className={inputCls} value={itemCode} onChange={(e) => setItemCode(e.target.value)} /></FormField>
            <FormField label="Tổng nhu cầu gộp"><input className={inputCls} value={grossQty} onChange={(e) => setGrossQty(e.target.value)} /></FormField>
            <FormField label="Tồn khả dụng"><input className={inputCls} value={onHand} onChange={(e) => setOnHand(e.target.value)} /></FormField>
            <FormField label="Đang đặt PO"><input className={inputCls} value={onOrder} onChange={(e) => setOnOrder(e.target.value)} /></FormField>
            <div><Button type="submit" pending={calcMut.isPending}>Tính nhu cầu mua ròng</Button></div>
          </form>
          {(calcQ.data ?? []).length > 0 && (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Mã tính</th><th className={thCls}>Vật tư</th><th className={thRightCls}>Nhu cầu gộp</th><th className={thRightCls}>Tồn kho</th><th className={thRightCls}>Đang đặt</th><th className={thRightCls}>Cần mua ròng</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {(calcQ.data ?? []).map((c) => (
                    <tr key={c.id}><td className="px-3 py-2 font-mono text-xs">{c.calcNo}</td><td className="px-3 py-2">{c.itemCode}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(c.grossRequiredQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(c.onHandQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(c.onOrderQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums font-semibold">{formatDecimal(c.netPurchaseQty, { locale: i18n.language })}</td></tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>

        <SectionCard title="Bảng giá chào nhà cung cấp" count={priceQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); priceMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-3 items-end">
            <FormField label="Mã NCC"><input className={inputCls} value={supCode} onChange={(e) => setSupCode(e.target.value)} /></FormField>
            <FormField label="ĐVT"><input className={inputCls} value={uomCode} onChange={(e) => setUomCode(e.target.value)} /></FormField>
            <FormField label="SL tối thiểu"><input className={inputCls} value={minQty} onChange={(e) => setMinQty(e.target.value)} /></FormField>
            <FormField label="Đơn giá (VND)"><input className={inputCls} value={unitPrice} onChange={(e) => setUnitPrice(e.target.value)} /></FormField>
            <FormField label="Hiệu lực từ"><input className={inputCls} value={validFrom} onChange={(e) => setValidFrom(e.target.value)} /></FormField>
            <div><Button type="submit" variant="secondary" pending={priceMut.isPending}>Lưu giá NCC</Button></div>
          </form>
          {(priceQ.data ?? []).length > 0 && (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>NCC</th><th className={thCls}>Vật tư</th><th className={thRightCls}>SL tối thiểu</th><th className={thRightCls}>Đơn giá</th><th className={thCls}>Hiệu lực</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {(priceQ.data ?? []).map((p) => (
                    <tr key={p.id}><td className="px-3 py-2 font-mono text-xs">{p.supplierCode}</td><td className="px-3 py-2">{p.itemCode} ({p.uomCode})</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(p.minQty, { locale: i18n.language })}</td><td className="px-3 py-2 text-right tabular-nums font-medium">{formatDecimal(p.unitPrice, { locale: i18n.language })} {p.currencyCode}</td><td className="px-3 py-2">{p.validFrom}</td></tr>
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

export function HrmSymbolsCalendarPage() {
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const allowed = scope.can('hrm.timekeeping_symbol_cal.manage');

  const [symCode, setSymCode] = useState('X');
  const [symName, setSymName] = useState('Làm việc đủ công');
  const [symKind, setSymKind] = useState('attendance');
  const [factor, setFactor] = useState('1');
  const [deptCode, setDeptCode] = useState('PHONG-SX');
  const [calDate, setCalDate] = useState('2026-12-26');
  const [dayKind, setDayKind] = useState('makeup_workday');

  const symQ = useQuery({ queryKey: scope.key('vg', 'sym'), queryFn: async ({ signal }) => (await apiFetch<SymbolDto[]>(`${base}/verp-gap/hrm/symbols`, { signal })).data, enabled: allowed });
  const calQ = useQuery({ queryKey: scope.key('vg', 'dcal'), queryFn: async ({ signal }) => (await apiFetch<DeptCalDto[]>(`${base}/verp-gap/hrm/dept-calendars`, { signal })).data, enabled: allowed });

  const symMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/hrm/symbols`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { symbolCode: symCode, symbolName: symName, symbolKind: symKind, workUnitFactor: factor, isPaid: true } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'sym') }),
  });
  const calMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/hrm/dept-calendars`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { departmentCode: deptCode, calendarDate: calDate, dayKind, shiftCode: 'CA-1', note: 'Lịch làm bù phòng ban' } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'dcal') }),
  });

  if (!allowed) return <PermissionDeniedState />;

  return (
    <DocumentFrame title="Ký hiệu chấm công & Lịch làm việc phòng ban" status="active" subtitle="Danh mục ký hiệu công/nghỉ phép (X, P, KP, O, TS) và lịch làm việc/nghỉ bù riêng theo từng phòng ban">
      <div className="space-y-6">
        <SectionCard title="Ký hiệu chấm công & nghỉ phép" count={symQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); symMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-5 items-end">
            <FormField label="Mã ký hiệu"><input className={inputCls} value={symCode} onChange={(e) => setSymCode(e.target.value)} /></FormField>
            <FormField label="Tên ký hiệu"><input className={inputCls} value={symName} onChange={(e) => setSymName(e.target.value)} /></FormField>
            <FormField label="Phân loại">
              <select className={inputCls} value={symKind} onChange={(e) => setSymKind(e.target.value)}>
                <option value="attendance">Đi làm</option><option value="absence">Nghỉ phép / Vắng</option><option value="overtime">Tăng ca</option>
              </select>
            </FormField>
            <FormField label="Hệ số công"><input className={inputCls} value={factor} onChange={(e) => setFactor(e.target.value)} /></FormField>
            <div><Button type="submit" pending={symMut.isPending}>Thêm ký hiệu</Button></div>
          </form>
          {(symQ.data ?? []).length > 0 && (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Ký hiệu</th><th className={thCls}>Diễn giải</th><th className={thCls}>Loại</th><th className={thRightCls}>Hệ số công</th><th className={thCls}>Hưởng lương</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {(symQ.data ?? []).map((s) => (
                    <tr key={s.id}><td className="px-3 py-2 font-mono font-semibold">{s.symbolCode}</td><td className="px-3 py-2">{s.symbolName}</td><td className="px-3 py-2">{s.symbolKind}</td><td className="px-3 py-2 text-right tabular-nums">{s.workUnitFactor}</td><td className="px-3 py-2"><StatusBadge status={s.isPaid ? 'active' : 'pending'} /></td></tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>

        <SectionCard title="Lịch làm việc theo phòng ban" count={calQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); calMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4 items-end">
            <FormField label="Mã phòng ban"><input className={inputCls} value={deptCode} onChange={(e) => setDeptCode(e.target.value)} /></FormField>
            <FormField label="Ngày (YYYY-MM-DD)"><input className={inputCls} value={calDate} onChange={(e) => setCalDate(e.target.value)} /></FormField>
            <FormField label="Loại ngày">
              <select className={inputCls} value={dayKind} onChange={(e) => setDayKind(e.target.value)}>
                <option value="workday">Ngày làm việc</option><option value="day_off">Ngày nghỉ</option><option value="makeup_workday">Ngày làm bù</option>
              </select>
            </FormField>
            <div><Button type="submit" variant="secondary" pending={calMut.isPending}>Lưu lịch phòng ban</Button></div>
          </form>
          {(calQ.data ?? []).length > 0 && (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Phòng ban</th><th className={thCls}>Ngày</th><th className={thCls}>Loại ngày</th><th className={thCls}>Ca áp dụng</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {(calQ.data ?? []).map((c) => (
                    <tr key={c.id}><td className="px-3 py-2 font-mono text-xs">{c.departmentCode}</td><td className="px-3 py-2">{c.calendarDate}</td><td className="px-3 py-2">{c.dayKind}</td><td className="px-3 py-2">{c.shiftCode ?? '—'}</td></tr>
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

export function CfgBarcodeGuidesPage() {
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const canBarcode = scope.can('cfg.barcode_notify.manage');
  const canGuide = scope.can('cfg.guide.manage');

  const [cfgCode, setCfgCode] = useState('QR-ITEM-01');
  const [stdKind, setStdKind] = useState('QR');
  const [pattern, setPattern] = useState('{SKU}-{LOT}-{QTY}');
  const [nTitle, setNTitle] = useState('Nhắc chốt kỳ kế toán tháng 12');
  const [nBody, setNBody] = useState('Vui lòng hoàn tất đối soát công nợ và kiểm kê kho trước 17:00.');
  const [gCode, setGCode] = useState('SOP-INV-01');
  const [gMod, setGMod] = useState('INV');
  const [gTitle, setGTitle] = useState('Quy trình nhập xuất kho & kiểm kê cuối tháng');

  const barQ = useQuery({ queryKey: scope.key('vg', 'bar'), queryFn: async ({ signal }) => (await apiFetch<BarcodeDto[]>(`${base}/verp-gap/cfg/barcodes`, { signal })).data, enabled: canBarcode });
  const notQ = useQuery({ queryKey: scope.key('vg', 'not'), queryFn: async ({ signal }) => (await apiFetch<NotifyDto[]>(`${base}/verp-gap/cfg/notifications`, { signal })).data, enabled: canBarcode });
  const guiQ = useQuery({ queryKey: scope.key('vg', 'gui'), queryFn: async ({ signal }) => (await apiFetch<GuideDto[]>(`${base}/verp-gap/cfg/guides`, { signal })).data, enabled: canGuide });

  const barMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/cfg/barcodes`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { configCode: cfgCode, standardKind: stdKind, prefix: 'ERP-', patternTemplate: pattern } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'bar') }),
  });
  const notMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/cfg/notifications`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { title: nTitle, body: nBody, severity: 'warning', refRoute: '/workspace' } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'not') }),
  });
  const readMut = useMutation({
    mutationFn: (n: NotifyDto) => apiFetch(`${base}/verp-gap/cfg/notifications/${n.id}/read`, { method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${n.version}"` }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'not') }),
  });
  const guiMut = useMutation({
    mutationFn: () => apiFetch(`${base}/verp-gap/cfg/guides`, { method: 'POST', idempotencyKey: crypto.randomUUID(), body: { guideCode: gCode, moduleCode: gMod, title: gTitle, contentMd: '1. Kiểm tra phiếu yêu cầu\n2. Quét mã vạch/QR\n3. Xác nhận tồn kho.' } }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'gui') }),
  });

  if (!canBarcode && !canGuide) return <PermissionDeniedState />;

  return (
    <DocumentFrame title="Mã vạch / QR, Thông báo nội bộ & Kho hướng dẫn SOP" status="active" subtitle="Cấu hình chuẩn tem mã vạch/QR Code, trung tâm thông báo vận hành và tài liệu hướng dẫn nghiệp vụ theo phân hệ">
      <div className="space-y-6">
        {canBarcode && (
          <SectionCard title="Cấu hình mã vạch & QR Code" count={barQ.data?.length ?? 0}>
            <form onSubmit={(e) => { e.preventDefault(); barMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4 items-end">
              <FormField label="Mã cấu hình"><input className={inputCls} value={cfgCode} onChange={(e) => setCfgCode(e.target.value)} /></FormField>
              <FormField label="Chuẩn mã">
                <select className={inputCls} value={stdKind} onChange={(e) => setStdKind(e.target.value)}>
                  <option value="QR">QR Code</option><option value="CODE128">CODE128</option><option value="EAN13">EAN-13</option><option value="GS1_128">GS1-128</option>
                </select>
              </FormField>
              <FormField label="Mẫu dữ liệu"><input className={inputCls} value={pattern} onChange={(e) => setPattern(e.target.value)} /></FormField>
              <div><Button type="submit" pending={barMut.isPending}>Lưu cấu hình</Button></div>
            </form>
            {(barQ.data ?? []).length > 0 && (
              <div className={tableWrapCls}>
                <table className="w-full text-sm">
                  <thead><tr className="border-b border-line"><th className={thCls}>Mã cấu hình</th><th className={thCls}>Chuẩn</th><th className={thCls}>Tiền tố</th><th className={thCls}>Mẫu dữ liệu</th></tr></thead>
                  <tbody className="divide-y divide-line">
                    {(barQ.data ?? []).map((b) => (
                      <tr key={b.id}><td className="px-3 py-2 font-mono text-xs">{b.configCode}</td><td className="px-3 py-2">{b.standardKind}</td><td className="px-3 py-2 font-mono text-xs">{b.prefix}</td><td className="px-3 py-2 font-mono text-xs">{b.patternTemplate}</td></tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </SectionCard>
        )}

        {canBarcode && (
          <SectionCard title="Trung tâm thông báo nội bộ" count={notQ.data?.length ?? 0}>
            <form onSubmit={(e) => { e.preventDefault(); notMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-3 items-end">
              <FormField label="Tiêu đề thông báo"><input className={inputCls} value={nTitle} onChange={(e) => setNTitle(e.target.value)} /></FormField>
              <FormField label="Nội dung"><input className={inputCls} value={nBody} onChange={(e) => setNBody(e.target.value)} /></FormField>
              <div><Button type="submit" variant="secondary" pending={notMut.isPending}>Gửi thông báo</Button></div>
            </form>
            {notQ.isPending ? <LoadingState /> : notQ.isError ? <ErrorState problem={isApiError(notQ.error) ? notQ.error.toProblem() : null} onRetry={() => void notQ.refetch()} /> : notQ.data.length === 0 ? <EmptyState title="Chưa có thông báo nào." /> : (
              <div className="divide-y divide-line rounded-surface border border-line">
                {notQ.data.map((n) => (
                  <div key={n.id} className="flex flex-wrap items-center justify-between gap-2 px-4 py-3 text-sm">
                    <div>
                      <div className="font-medium text-fg">{n.title}</div>
                      <div className="text-xs text-fg-muted">{n.body}</div>
                    </div>
                    <div className="flex items-center gap-2">
                      <StatusBadge status={n.isRead ? 'done' : 'pending'} />
                      {!n.isRead && <Button variant="secondary" pending={readMut.isPending} onClick={() => readMut.mutate(n)}>Đánh dấu đã đọc</Button>}
                    </div>
                  </div>
                ))}
              </div>
            )}
          </SectionCard>
        )}

        {canGuide && (
          <SectionCard title="Kho hướng dẫn sử dụng / SOP nội bộ" count={guiQ.data?.length ?? 0}>
            <form onSubmit={(e) => { e.preventDefault(); guiMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4 items-end">
              <FormField label="Mã SOP"><input className={inputCls} value={gCode} onChange={(e) => setGCode(e.target.value)} /></FormField>
              <FormField label="Phân hệ"><input className={inputCls} value={gMod} onChange={(e) => setGMod(e.target.value)} /></FormField>
              <FormField label="Tiêu đề hướng dẫn"><input className={inputCls} value={gTitle} onChange={(e) => setGTitle(e.target.value)} /></FormField>
              <div><Button type="submit" pending={guiMut.isPending}>Xuất bản hướng dẫn</Button></div>
            </form>
            {(guiQ.data ?? []).length > 0 && (
              <div className={tableWrapCls}>
                <table className="w-full text-sm">
                  <thead><tr className="border-b border-line"><th className={thCls}>Mã SOP</th><th className={thCls}>Phân hệ</th><th className={thCls}>Tiêu đề</th><th className={thCls}>Trạng thái</th></tr></thead>
                  <tbody className="divide-y divide-line">
                    {(guiQ.data ?? []).map((g) => (
                      <tr key={g.id}><td className="px-3 py-2 font-mono text-xs">{g.guideCode}</td><td className="px-3 py-2">{g.moduleCode}</td><td className="px-3 py-2">{g.title}</td><td className="px-3 py-2"><StatusBadge status={g.isPublished ? 'active' : 'draft'} /></td></tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </SectionCard>
        )}
      </div>
    </DocumentFrame>
  );
}
