import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath } from '@erp/api-client';
import { DocumentFrame, EmptyState, ErrorState, LoadingState, PermissionDeniedState, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { isApiError } from '../api/problem';
import { useCompanyScope } from '../session/CompanyScope';

type Row = Record<string, unknown>;

async function fetchItems(url: string, signal: AbortSignal): Promise<Row[]> {
  const res = await apiFetch<{ items?: Row[] }>(url, { signal });
  return Array.isArray(res.data?.items) ? res.data.items : [];
}

function MListScreen({ titleKey, queryName, endpoint, permission, columns }: {
  titleKey: string;
  queryName: string;
  endpoint: string;
  permission: string;
  columns: Array<{ key: string; label: string; numeric?: boolean }>;
}) {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const allowed = scope.can(permission);
  const q = useQuery({
    queryKey: scope.key('m', queryName),
    queryFn: ({ signal }) => fetchItems(`${base}${endpoint}`, signal),
    enabled: allowed,
  });

  if (!allowed) return <PermissionDeniedState />;

  return (
    <DocumentFrame title={t(titleKey)} status="active">
      {q.isPending ? (
        <LoadingState />
      ) : q.isError ? (
        <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      ) : q.data.length === 0 ? (
        <EmptyState title={t('s2.empty')} />
      ) : (
        <div className="overflow-x-auto rounded-surface border border-line bg-surface">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b border-line text-fg-muted">
                {columns.map((c) => (
                  <th key={c.key} className={c.numeric ? 'px-4 py-2 text-right font-medium' : 'px-4 py-2 text-left font-medium'}>{c.label}</th>
                ))}
              </tr>
            </thead>
            <tbody className="divide-y divide-line">
              {q.data.map((row, idx) => (
                <tr key={String(row.id ?? idx)}>
                  {columns.map((c) => {
                    const raw = row[c.key];
                    const text = c.numeric && raw !== null && raw !== undefined ? formatDecimal(String(raw), { locale: i18n.language }) : String(raw ?? '—');
                    return <td key={c.key} className={c.numeric ? 'px-4 py-2 text-right tabular-nums' : 'px-4 py-2'}>{text}</td>;
                  })}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </DocumentFrame>
  );
}

export function ExtensionsHubPage() {
  return <MListScreen titleKey="modules.EXT" queryName="ext-contracts" endpoint="/extensions/blanket-contracts" permission="comm.blanket_contract.manage"
    columns={[{ key: 'contractNo', label: 'Code' }, { key: 'direction', label: 'Direction' }, { key: 'committedAmount', label: 'Committed', numeric: true }, { key: 'releasedAmount', label: 'Released', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
export function WmsOperationsPage() {
  return <MListScreen titleKey="modules.WMS" queryName="wms-bins" endpoint="/supply-mfg/wms/bins" permission="wms.operations.manage"
    columns={[{ key: 'zoneCode', label: 'Zone' }, { key: 'binCode', label: 'Bin' }, { key: 'maxWeightKg', label: 'Max kg', numeric: true }, { key: 'usedWeightKg', label: 'Used kg', numeric: true }, { key: 'hazardClass', label: 'Hazard' }]} />;
}
export function ScmShipmentsPage() {
  return <MListScreen titleKey="modules.SCM" queryName="scm-shipments" endpoint="/supply-mfg/scm/shipments" permission="scm.shipment.manage"
    columns={[{ key: 'shipmentNo', label: 'Shipment' }, { key: 'direction', label: 'Direction' }, { key: 'carrierCode', label: 'Carrier' }, { key: 'quotedFreight', label: 'Quoted', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
export function ManufacturingOrdersPage() {
  return <MListScreen titleKey="modules.MFG" queryName="mfg-orders" endpoint="/supply-mfg/mfg/production-orders" permission="mfg.production.manage"
    columns={[{ key: 'orderNo', label: 'Order' }, { key: 'plannedQty', label: 'Planned', numeric: true }, { key: 'completedQty', label: 'Completed', numeric: true }, { key: 'wipCost', label: 'WIP', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
export function BudgetEnvelopesPage() {
  return <MListScreen titleKey="modules.BUD" queryName="bud-envelopes" endpoint="/bud-cst-hrm/budgets" permission="bud.envelope.manage"
    columns={[{ key: 'budgetCode', label: 'Budget' }, { key: 'costCenterCode', label: 'Cost center' }, { key: 'envelopeAmount', label: 'Envelope', numeric: true }, { key: 'committedAmount', label: 'Committed', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
export function HrmEmployeesPage() {
  return <MListScreen titleKey="modules.HRM" queryName="hrm-employees" endpoint="/bud-cst-hrm/employees" permission="hrm.employee.manage"
    columns={[{ key: 'employeeCode', label: 'Code' }, { key: 'fullName', label: 'Name' }, { key: 'positionCode', label: 'Position' }, { key: 'leaveBalanceDays', label: 'Leave', numeric: true }, { key: 'contractStatus', label: 'Status' }]} />;
}
export function PayrollRunsPage() {
  return <MListScreen titleKey="modules.PAY" queryName="pay-runs" endpoint="/bud-cst-hrm/payroll-runs" permission="pay.run.manage"
    columns={[{ key: 'runCode', label: 'Run' }, { key: 'periodYm', label: 'Period' }, { key: 'grossTotal', label: 'Gross', numeric: true }, { key: 'netPayTotal', label: 'Net', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
export function ProjectsHubPage() {
  return <MListScreen titleKey="modules.PRJ" queryName="prj-list" endpoint="/prj-svc-ret/projects" permission="prj.project.manage"
    columns={[{ key: 'projectCode', label: 'Project' }, { key: 'name', label: 'Name' }, { key: 'billingModel', label: 'Model' }, { key: 'baselineBudget', label: 'Baseline', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
export function ServiceTicketsPage() {
  return <MListScreen titleKey="modules.SVC" queryName="svc-tickets" endpoint="/prj-svc-ret/service-tickets" permission="svc.ticket.manage"
    columns={[{ key: 'ticketNo', label: 'Ticket' }, { key: 'installedAssetCode', label: 'Asset' }, { key: 'entitlementKind', label: 'Entitlement' }, { key: 'severity', label: 'Severity' }, { key: 'status', label: 'Status' }]} />;
}
export function RetailPosPage() {
  return <MListScreen titleKey="modules.RET" queryName="ret-shifts" endpoint="/prj-svc-ret/pos/shifts" permission="ret.pos.operate"
    columns={[{ key: 'storeCode', label: 'Store' }, { key: 'registerCode', label: 'Register' }, { key: 'shiftNo', label: 'Shift' }, { key: 'expectedCash', label: 'Expected', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
