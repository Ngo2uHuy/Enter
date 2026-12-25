import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Select } from '@erp/design-system';
import { listOrgUnits } from '../foundation/api';
import { useCompanyScope } from '../session/CompanyScope';

/** Bộ chọn chi nhánh trong phạm vi 1 công ty (FND-03 org_unit loại branch). */
export function BranchSelector() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const canView = scope.can('fnd.org_unit.view');

  const q = useQuery({
    queryKey: scope.key('fnd', 'branches-header'),
    queryFn: ({ signal }) => listOrgUnits(scope.basePath, undefined, signal),
    enabled: canView,
    staleTime: 60_000,
  });

  if (!canView) return null;
  const branches = (q.data?.items ?? []).filter((u) => u.state === 'active' && u.unitType === 'branch');
  const options = [
    { value: '', label: t('shell.allBranches') },
    ...branches.map((b) => ({ value: b.id, label: `${b.code} — ${b.name}` })),
  ];

  return (
    <label className="hidden min-w-0 items-center gap-2 text-sm sm:flex md:max-w-xs">
      <span className="hidden shrink-0 text-fg-muted lg:inline">{t('shell.branch')}</span>
      <Select
        aria-label={t('shell.branchSelectorLabel')}
        className="min-w-0 w-full"
        options={options}
        value={scope.activeBranchId ?? ''}
        onChange={(e) => scope.setActiveBranchId(e.target.value || null)}
      />
    </label>
  );
}
