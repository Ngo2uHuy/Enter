import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, PermissionDeniedState, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { useCompanyScope } from '../session/CompanyScope';
import { SectionCard, StatusBadge, inputCls, tableWrapCls, thCls, thRightCls } from './uiHelpers';
import { exportRowsToCsv } from './exportCsv';

interface PlanRow { id: string; planNo: string; periodYm: string; itemCode: string; plannedQty: string; shiftCode: string; status: string; }
interface AssignRow { id: string; assignNo: string; productionOrderNo: string; stepCode: string; workCenterCode: string; assignedQty: string; completedQty: string; status: string; }
interface MoldRow { id: string; moldCode: string; moldName: string; workStepCode: string; shotCount: number; maxShotCount: number; status: string; }
interface PkgRow { id: string; packageCode: string; warehouseCode: string; locationPathCode: string; itemCode: string; primaryQty: string; status: string; }

export function MfgKioskBoardPage() {
  const { i18n } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);

  const [scanCode, setScanCode] = useState('');
  const [autoRefresh, setAutoRefresh] = useState(true);

  const canView = scope.can('mfg.plan.manage') || scope.can('mfg.work_step.manage');
  const refetchInterval = autoRefresh ? 30_000 : false;

  const plansQ = useQuery({
    queryKey: scope.key('kiosk', 'plans'),
    queryFn: async ({ signal }) => (await apiFetch<PlanRow[]>(`${base}/verp-suite/mfg/plans`, { signal })).data,
    enabled: canView,
    refetchInterval,
  });
  const assignQ = useQuery({
    queryKey: scope.key('kiosk', 'assignments'),
    queryFn: async ({ signal }) => (await apiFetch<AssignRow[]>(`${base}/verp-suite/mfg/assignments`, { signal })).data,
    enabled: canView,
    refetchInterval,
  });
  const moldsQ = useQuery({
    queryKey: scope.key('kiosk', 'molds'),
    queryFn: async ({ signal }) => (await apiFetch<MoldRow[]>(`${base}/verp-gap/mfg/molds`, { signal })).data,
    enabled: canView && scope.can('mfg.mold_semi.manage'),
    refetchInterval,
  });
  const pkgsQ = useQuery({
    queryKey: scope.key('kiosk', 'packages'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: PkgRow[] }>(`${base}/verp-modules/packages`, { signal })).data.items,
    enabled: canView && scope.can('inv.package.manage'),
    refetchInterval,
  });

  if (!canView) return <PermissionDeniedState />;

  const q = scanCode.trim().toLowerCase();
  const plans = (plansQ.data ?? []).filter((p) => !q || p.planNo.toLowerCase().includes(q) || p.itemCode.toLowerCase().includes(q));
  const assigns = (assignQ.data ?? []).filter((a) => !q || a.assignNo.toLowerCase().includes(q) || a.productionOrderNo.toLowerCase().includes(q) || a.stepCode.toLowerCase().includes(q) || a.workCenterCode.toLowerCase().includes(q));
  const alertMolds = (moldsQ.data ?? []).filter((m) => m.status === 'maintenance' || m.shotCount >= m.maxShotCount);
  const matchedPkgs = q ? (pkgsQ.data ?? []).filter((p) => p.packageCode.toLowerCase().includes(q) || p.itemCode.toLowerCase().includes(q) || p.locationPathCode.toLowerCase().includes(q)) : [];

  return (
    <DocumentFrame
      title="Bảng tiến độ Xưởng (Kiosk / TV Mode)"
      status={autoRefresh ? 'Tự làm mới 30s' : 'Thủ công'}
      subtitle="Tra cứu nhanh bằng quét mã QR/Barcode (LSX, Công đoạn, Kiện hàng) và theo dõi trực quan tiến độ sản xuất tại xưởng"
      actions={
        <div className="flex flex-wrap items-center gap-2">
          <Button variant="secondary" onClick={() => setAutoRefresh((v) => !v)}>
            {autoRefresh ? 'Tắt tự làm mới' : 'Bật tự làm mới 30s'}
          </Button>
          <Button
            variant="secondary"
            onClick={() =>
              exportRowsToCsv(
                'tien-do-san-xuat-xuong.csv',
                [
                  { header: 'Phiếu giao việc', value: (r) => r.assignNo },
                  { header: 'LSX', value: (r) => r.productionOrderNo },
                  { header: 'Công đoạn', value: (r) => r.stepCode },
                  { header: 'Tổ / Máy', value: (r) => r.workCenterCode },
                  { header: 'SL giao', value: (r) => r.assignedQty },
                  { header: 'SL hoàn thành', value: (r) => r.completedQty },
                  { header: 'Trạng thái', value: (r) => r.status },
                ],
                assigns,
              )
            }
          >
            Xuất Excel (CSV)
          </Button>
        </div>
      }
    >
      <div className="space-y-6">
        {/* Kiosk Quick Scan / Lookup Bar */}
        <SectionCard title="Quét mã QR / Barcode tra cứu nhanh tại xưởng">
          <div className="flex flex-wrap items-center gap-3">
            <input
              className={`${inputCls} max-w-md font-mono`}
              placeholder="Quét hoặc nhập mã LSX, phiếu giao việc, công đoạn, mã kiện hàng…"
              value={scanCode}
              onChange={(e) => setScanCode(e.target.value)}
            />
            {scanCode && (
              <Button variant="secondary" onClick={() => setScanCode('')}>Xóa lọc</Button>
            )}
            <span className="text-xs text-fg-muted">
              Đang hiển thị: <strong>{plans.length}</strong> kế hoạch • <strong>{assigns.length}</strong> phiếu giao việc
            </span>
          </div>
          {matchedPkgs.length > 0 && (
            <div className="mt-3 rounded-control border border-accent/40 bg-accent/5 p-3 text-xs">
              <div className="font-semibold text-fg">Kiện hàng khớp mã quét ({matchedPkgs.length}):</div>
              <div className="mt-1 flex flex-wrap gap-3">
                {matchedPkgs.map((p) => (
                  <span key={p.id} className="rounded bg-surface px-2 py-1 font-mono border border-line">
                    {p.packageCode} • {p.itemCode} • {p.warehouseCode}/{p.locationPathCode} (SL: {p.primaryQty})
                  </span>
                ))}
              </div>
            </div>
          )}
        </SectionCard>

        {/* Mold Maintenance Alerts */}
        {alertMolds.length > 0 && (
          <div className="rounded-surface border border-rose-300 bg-rose-50/80 p-4 text-sm text-rose-900 dark:border-rose-800 dark:bg-rose-950/40 dark:text-rose-200">
            <div className="font-semibold">Cảnh báo bảo trì khuôn mẫu ({alertMolds.length}):</div>
            <ul className="mt-1 list-disc pl-5 text-xs space-y-0.5">
              {alertMolds.map((m) => (
                <li key={m.id}>
                  <span className="font-mono font-semibold">{m.moldCode}</span> — {m.moldName} (Công đoạn {m.workStepCode}): đã đạt <strong>{m.shotCount.toLocaleString('vi-VN')} / {m.maxShotCount.toLocaleString('vi-VN')}</strong> lượt dập.
                </li>
              ))}
            </ul>
          </div>
        )}

        {/* Active Production Assignments Board */}
        <SectionCard title="Bảng tiến độ giao việc theo công đoạn" count={assigns.length}>
          {assigns.length === 0 ? (
            <p className="text-sm text-fg-muted">Chưa có phiếu giao việc sản xuất nào khớp bộ lọc.</p>
          ) : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Phiếu giao việc</th>
                    <th className={thCls}>Lệnh SX</th>
                    <th className={thCls}>Công đoạn</th>
                    <th className={thCls}>Tổ / Máy</th>
                    <th className={thRightCls}>SL giao</th>
                    <th className={thRightCls}>Hoàn thành</th>
                    <th className={thCls}>Trạng thái</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {assigns.map((a) => (
                    <tr key={a.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2.5 font-mono text-xs font-semibold">{a.assignNo}</td>
                      <td className="px-3 py-2.5 font-mono text-xs">{a.productionOrderNo}</td>
                      <td className="px-3 py-2.5">{a.stepCode}</td>
                      <td className="px-3 py-2.5">{a.workCenterCode}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(a.assignedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums font-medium">{formatDecimal(a.completedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5"><StatusBadge status={a.status} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>

        {/* Active Production Plans */}
        <SectionCard title="Kế hoạch sản xuất đang chạy" count={plans.length}>
          {plans.length === 0 ? (
            <p className="text-sm text-fg-muted">Chưa có kế hoạch sản xuất nào.</p>
          ) : (
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              {plans.map((p) => (
                <div key={p.id} className="rounded-surface border border-line bg-surface p-4 shadow-2xs">
                  <div className="flex items-center justify-between gap-2">
                    <span className="font-mono text-xs font-semibold text-fg">{p.planNo}</span>
                    <StatusBadge status={p.status} />
                  </div>
                  <div className="mt-2 text-base font-bold text-fg">{p.itemCode}</div>
                  <div className="mt-1 flex items-center justify-between text-xs text-fg-muted">
                    <span>Kỳ: {p.periodYm} • Ca: {p.shiftCode}</span>
                    <span className="font-mono font-semibold text-fg tabular-nums">
                      SL: {formatDecimal(p.plannedQty, { locale: i18n.language })}
                    </span>
                  </div>
                </div>
              ))}
            </div>
          )}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}
