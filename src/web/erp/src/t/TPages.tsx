import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { DocumentFrame, EmptyState, ErrorState, LoadingState, PermissionDeniedState, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { isApiError } from '../api/problem';
import { useCompanyScope } from '../session/CompanyScope';

type Row = Record<string, unknown>;

async function fetchItems(url: string, signal: AbortSignal): Promise<Row[]> {
  const res = await apiFetch<{ items?: Row[] }>(url, { signal });
  return Array.isArray(res.data?.items) ? res.data.items : [];
}

function TListScreen({ titleKey, queryName, endpoint, permission, columns }: {
  titleKey: string;
  queryName: string;
  endpoint: string;
  permission: string;
  columns: Array<{ key: string; label: string; numeric?: boolean }>;
}) {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const base = tenantBasePath(scope.tenantId);
  const allowed = scope.can(permission);
  const q = useQuery({
    queryKey: scope.key('t', queryName),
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

export function DataResidencyPage() {
  return <TListScreen titleKey="modules.OPS" queryName="t-residency" endpoint="/global/residency" permission="global.residency.manage"
    columns={[{ key: 'policyCode', label: 'Policy' }, { key: 'allowedRegions', label: 'Allowed regions' }, { key: 'releaseRing', label: 'Ring' }, { key: 'status', label: 'Status' }]} />;
}
export function GroupRestatementPage() {
  return <TListScreen titleKey="modules.CON" queryName="t-restatement" endpoint="/global/restatements" permission="global.restatement.manage"
    columns={[{ key: 'packCode', label: 'Pack' }, { key: 'periodYm', label: 'Period' }, { key: 'restatementNo', label: 'Rev', numeric: true }, { key: 'equityAdjustment', label: 'Equity adj', numeric: true }, { key: 'status', label: 'Status' }]} />;
}
export function AiGovernancePage() {
  return <TListScreen titleKey="modules.EXT" queryName="t-ai-gov" endpoint="/global/ai-governance" permission="global.ai_governance.manage"
    columns={[{ key: 'providerRegion', label: 'Region' }, { key: 'monthlyBudgetVnd', label: 'Budget (VND)', numeric: true }, { key: 'assessmentKind', label: 'Assessment' }, { key: 'killSwitchEnabled', label: 'Kill switch' }]} />;
}
