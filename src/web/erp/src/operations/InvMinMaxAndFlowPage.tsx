import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, PermissionDeniedState, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { useCompanyScope } from '../session/CompanyScope';
import { SectionCard, StatusBadge, tableWrapCls, thCls, thRightCls } from './uiHelpers';
import { exportRowsToCsv } from './exportCsv';

interface ResvRow { id: string; reservationNo: string; sourceKind: string; sourceRefNo: string; warehouseCode: string; itemCode: string; requestedQty: string; reservedQty: string; shortageQty: string; status: string; }
interface MrpRow { id: string; calcNo: string; periodYm: string; itemCode: string; grossRequiredQty: string; onHandQty: string; onOrderQty: string; netPurchaseQty: string; }
interface ProgressRow { id: string; orderNo: string; lineNo: number; itemCode: string; priorityLevel: number; orderedQty: string; reservedQty: string; deliveredQty: string; invoicedQty: string; fulfillmentStatus: string; }

export function InvMinMaxAndFlowPage() {
  const { i18n } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const navBase = `/t/${encodeURIComponent(scope.tenantId)}/c/${encodeURIComponent(scope.companyId)}`;
  const allowed = scope.can('inv.reservation.manage') || scope.can('pur.material_calc_pricing.manage');

  const resvQ = useQuery({
    queryKey: scope.key('minmax', 'resv'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: ResvRow[] }>(`${base}/operations-practices/reservations`, { signal })).data.items,
    enabled: allowed && scope.can('inv.reservation.manage'),
  });
  const mrpQ = useQuery({
    queryKey: scope.key('minmax', 'mrp'),
    queryFn: async ({ signal }) => (await apiFetch<MrpRow[]>(`${base}/verp-gap/pur/material-calcs`, { signal })).data,
    enabled: allowed && scope.can('pur.material_calc_pricing.manage'),
  });
  const progQ = useQuery({
    queryKey: scope.key('minmax', 'prog'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: ProgressRow[] }>(`${base}/operations-practices/order-progress`, { signal })).data.items,
    enabled: allowed && scope.can('sal.order_progress.manage'),
  });

  if (!allowed) return <PermissionDeniedState />;

  const shortages = (resvQ.data ?? []).filter((r) => r.shortageQty !== '0' && r.shortageQty !== '0.0000' && r.status !== 'released');
  const netNeeds = (mrpQ.data ?? []).filter((m) => m.netPurchaseQty !== '0' && m.netPurchaseQty !== '0.0000');
  const flows = progQ.data ?? [];

  return (
    <DocumentFrame
      title="Cảnh báo thiếu tồn kho (Min/Max) & Chuỗi liên kết chứng từ"
      status="active"
      subtitle="Tổng hợp tự động các mã hàng thiếu tồn kho so với nhu cầu giữ hàng / MRP và theo dõi chuỗi chứng từ end-to-end"
      actions={
        <Button
          variant="secondary"
          onClick={() =>
            exportRowsToCsv(
              'canh-bao-thieu-ton-kho.csv',
              [
                { header: 'Mã phiên MRP', value: (r) => r.calcNo },
                { header: 'Kỳ', value: (r) => r.periodYm },
                { header: 'Mã vật tư', value: (r) => r.itemCode },
                { header: 'Nhu cầu gộp', value: (r) => r.grossRequiredQty },
                { header: 'Tồn khả dụng', value: (r) => r.onHandQty },
                { header: 'Đang đặt PO', value: (r) => r.onOrderQty },
                { header: 'Cần mua bổ sung', value: (r) => r.netPurchaseQty },
              ],
              netNeeds,
            )
          }
        >
          Xuất Excel cảnh báo (CSV)
        </Button>
      }
    >
      <div className="space-y-6">
        <SectionCard
          title="Cảnh báo vật tư cần mua bổ sung (dưới ngưỡng MRP)"
          count={netNeeds.length}
          action={<Link to={`${navBase}/purchasing/suggestions-tiers`} className="text-xs font-medium text-accent hover:underline">Lập đề xuất mua →</Link>}
        >
          {netNeeds.length === 0 ? (
            <p className="text-sm text-fg-muted">Không có vật tư nào đang thiếu so với nhu cầu MRP.</p>
          ) : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Phiên tính</th>
                    <th className={thCls}>Mã vật tư</th>
                    <th className={thRightCls}>Nhu cầu gộp</th>
                    <th className={thRightCls}>Tồn kho</th>
                    <th className={thRightCls}>Đang đặt PO</th>
                    <th className={thRightCls}>Cần mua ròng</th>
                    <th className={thCls}>Mức độ</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {netNeeds.map((m) => (
                    <tr key={m.id} className="hover:bg-muted/30">
                      <td className="px-3 py-2.5 font-mono text-xs">{m.calcNo} ({m.periodYm})</td>
                      <td className="px-3 py-2.5 font-medium">{m.itemCode}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(m.grossRequiredQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(m.onHandQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(m.onOrderQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums font-bold text-rose-600 dark:text-rose-400">
                        {formatDecimal(m.netPurchaseQty, { locale: i18n.language })}
                      </td>
                      <td className="px-3 py-2.5"><StatusBadge status="critical" /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>

        <SectionCard
          title="Cảnh báo thiếu hụt giữ hàng theo LSX / Đơn bán"
          count={shortages.length}
          action={<Link to={`${navBase}/inventory/material-reservations`} className="text-xs font-medium text-accent hover:underline">Mở phiếu giữ hàng →</Link>}
        >
          {shortages.length === 0 ? (
            <p className="text-sm text-fg-muted">Tất cả phiếu giữ hàng đều đã đủ tồn kho khả dụng.</p>
          ) : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Phiếu giữ</th>
                    <th className={thCls}>Chứng từ nguồn</th>
                    <th className={thCls}>Vật tư / Kho</th>
                    <th className={thRightCls}>Yêu cầu</th>
                    <th className={thRightCls}>Đã giữ</th>
                    <th className={thRightCls}>Còn thiếu</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {shortages.map((s) => (
                    <tr key={s.id} className="hover:bg-muted/30">
                      <td className="px-3 py-2.5 font-mono text-xs">{s.reservationNo}</td>
                      <td className="px-3 py-2.5">{s.sourceRefNo}</td>
                      <td className="px-3 py-2.5">{s.itemCode} ({s.warehouseCode})</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(s.requestedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums">{formatDecimal(s.reservedQty, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 text-right tabular-nums font-bold text-amber-600 dark:text-amber-400">
                        {formatDecimal(s.shortageQty, { locale: i18n.language })}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>

        <SectionCard title="Chuỗi liên kết chứng từ (Đặt hàng → Giữ kho → Giao hàng → Hóa đơn)" count={flows.length}>
          {flows.length === 0 ? (
            <p className="text-sm text-fg-muted">Chưa có dữ liệu tiến độ chuỗi chứng từ.</p>
          ) : (
            <div className="space-y-3">
              {flows.map((f) => (
                <div key={f.id} className="rounded-surface border border-line bg-surface p-4">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      <span className="font-mono text-xs font-bold text-fg">{f.orderNo} #{f.lineNo}</span>
                      <span className="text-xs text-fg-muted">• {f.itemCode}</span>
                    </div>
                    <StatusBadge status={f.fulfillmentStatus} />
                  </div>
                  <div className="mt-3 grid gap-2 text-center text-xs sm:grid-cols-4">
                    <div className="rounded-control border border-line bg-muted/40 p-2">
                      <div className="text-fg-muted">1. Đặt hàng (SO)</div>
                      <div className="mt-0.5 font-mono text-sm font-bold text-fg">{formatDecimal(f.orderedQty, { locale: i18n.language })}</div>
                    </div>
                    <div className="rounded-control border border-line bg-muted/40 p-2">
                      <div className="text-fg-muted">2. Giữ tồn kho</div>
                      <div className="mt-0.5 font-mono text-sm font-bold text-fg">{formatDecimal(f.reservedQty, { locale: i18n.language })}</div>
                    </div>
                    <div className="rounded-control border border-line bg-muted/40 p-2">
                      <div className="text-fg-muted">3. Đã giao hàng</div>
                      <div className="mt-0.5 font-mono text-sm font-bold text-fg">{formatDecimal(f.deliveredQty, { locale: i18n.language })}</div>
                    </div>
                    <div className="rounded-control border border-line bg-muted/40 p-2">
                      <div className="text-fg-muted">4. Xuất hóa đơn</div>
                      <div className="mt-0.5 font-mono text-sm font-bold text-fg">{formatDecimal(f.invoicedQty, { locale: i18n.language })}</div>
                    </div>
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
