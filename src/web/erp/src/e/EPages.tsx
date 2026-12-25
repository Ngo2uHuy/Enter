import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { companyBasePath, tenantBasePath } from '@erp/api-client';
import { DocumentFrame, EmptyState, ErrorState, LoadingState, PermissionDeniedState, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { isApiError } from '../api/problem';
import { useCompanyScope } from '../session/CompanyScope';

type Row = Record<string, unknown>;

async function fetchItems(url: string, signal: AbortSignal): Promise<Row[]> {
  const res = await apiFetch<{ items?: Row[] }>(url, { signal });
  return Array.isArray(res.data?.items) ? res.data.items : [];
}

function EListScreen({ titleKey, queryName, endpoint, permission, tenantScoped, columns }: {
  titleKey: string;
  queryName: string;
  endpoint: string;
  permission: string;
  tenantScoped?: boolean;
  columns: Array<{ key: string; label: string; numeric?: boolean }>;
}) {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const base = tenantScoped ? tenantBasePath(scope.tenantId) : companyBasePath(scope.tenantId, scope.companyId);
  const allowed = scope.can(permission);
  const q = useQuery({
    queryKey: scope.key('e', queryName),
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

export function IntercompanyPage() {
  return <EListScreen titleKey="modules.ICO" queryName="ic-tx" endpoint="/enterprise-group/intercompany" permission="ico.transaction.manage"
    columns={[{ key: 'icRefNo', label: 'Ref' }, { key: 'txKind', label: 'Kind' }, { key: 'dueToAmount', label: 'Due To', numeric: true }, { key: 'dueFromAmount', label: 'Due From', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
export function ConsolidationPackagesPage() {
  return <EListScreen titleKey="modules.CON" queryName="con-pkg" endpoint="/consolidation/packages" permission="con.package.manage" tenantScoped
    columns={[{ key: 'groupCode', label: 'Group' }, { key: 'periodYm', label: 'Period' }, { key: 'ownershipPct', label: 'Own %', numeric: true }, { key: 'icEliminationDebit', label: 'IC Elim', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
export function EpmScenariosPage() {
  return <EListScreen titleKey="modules.EPM" queryName="epm-scen" endpoint="/enterprise-group/epm/scenarios" permission="epm.scenario.manage"
    columns={[{ key: 'scenarioCode', label: 'Scenario' }, { key: 'planKind', label: 'Kind' }, { key: 'revenueTarget', label: 'Revenue', numeric: true }, { key: 'ebitdaTarget', label: 'EBITDA', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
export function EnterpriseGrcPage() {
  return <EListScreen titleKey="modules.GRC" queryName="grc-ent" endpoint="/enterprise-group/grc/risks" permission="grc.enterprise.manage"
    columns={[{ key: 'code', label: 'Code' }, { key: 'recordKind', label: 'Kind' }, { key: 'title', label: 'Title' }, { key: 'severity', label: 'Severity' }, { key: 'status', label: 'Status' }]} />;
}
export function CellPlacementsPage() {
  return <EListScreen titleKey="modules.FND" queryName="ent-cell" endpoint="/enterprise/placements" permission="ent.cell_placement.manage" tenantScoped
    columns={[{ key: 'cellCode', label: 'Cell' }, { key: 'regionCode', label: 'Region' }, { key: 'routingVersion', label: 'Route ver', numeric: true }, { key: 'retentionMonths', label: 'Retention (m)', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
