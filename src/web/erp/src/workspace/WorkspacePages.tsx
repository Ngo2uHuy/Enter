import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, PermissionDeniedState, ResponsiveTaskBar } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useIdempotencyKey } from '../api/idempotency';
import { routeRegistry } from '../routes/registry';
import { getWorkspacePref, saveWorkspacePref } from '../operations/api';

export function WorkspacePage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const client = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const key = useIdempotencyKey();
  const q = useQuery({ queryKey: scope.key('uxd', 'pref'), queryFn: ({ signal }) => getWorkspacePref(base, signal), enabled: scope.can('uxd.workspace.view') });
  const saveMut = useMutation({
    mutationFn: (density: string) => saveWorkspacePref(base, density, q.data?.pinnedRoutesJson ?? '[]', q.data?.onboardingStepsJson ?? '[]', key.get()),
    retry: false,
    onSuccess: () => { key.rotate(); void client.invalidateQueries({ queryKey: scope.key('uxd', 'pref') }); },
  });
  if (!scope.can('uxd.workspace.view')) return <PermissionDeniedState />;
  const allowed = routeRegistry.filter((r) => r.nav && !r.blockedBy && scope.can(r.permission)).slice(0, 12);
  const lang = i18n.language === 'en' ? 'en' : 'vi';
  const navBase = `/t/${encodeURIComponent(scope.tenantId)}/c/${encodeURIComponent(scope.companyId)}`;
  return (
    <DocumentFrame title={t('ops.workspaceTitle')} status={q.data?.density ?? 'comfortable'} subtitle={t('ops.workspaceDesc')}
      actions={<ResponsiveTaskBar><Button pending={saveMut.isPending} onClick={() => saveMut.mutate(q.data?.density === 'compact' ? 'comfortable' : 'compact')}>{t('ops.toggleDensity')}</Button></ResponsiveTaskBar>}>
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        {allowed.map((r) => (
          <Link key={r.path} to={`${navBase}/${r.path}`} className="rounded-surface border border-line bg-surface p-4 hover:border-fg-muted">
            <div className="text-xs font-mono text-fg-muted">{r.capability}</div>
            <div className="mt-1 font-medium">{r.title[lang]}</div>
          </Link>
        ))}
      </div>
    </DocumentFrame>
  );
}

export function OnboardingPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  if (!scope.can('uxd.onboarding.view')) return <PermissionDeniedState />;
  const steps = [
    { id: 'company', perm: 'fnd.legal_entity.view', path: 'foundation/legal-entities', label: t('ops.stepCompany') },
    { id: 'coa', perm: 'mdm.coa.view', path: 'master-data/chart-of-accounts', label: t('ops.stepCoa') },
    { id: 'periods', perm: 'fin.period.view', path: 'finance/periods', label: t('ops.stepPeriods') },
    { id: 'cutover', perm: 'int.cutover.view', path: 'integration/cutover', label: t('ops.stepCutover') },
  ].filter((s) => scope.can(s.perm));
  const navBase = `/t/${encodeURIComponent(scope.tenantId)}/c/${encodeURIComponent(scope.companyId)}`;
  return (
    <DocumentFrame title={t('ops.onboardingTitle')} status="active" subtitle={t('ops.onboardingDesc')}>
      <ol className="divide-y divide-line rounded-surface border border-line bg-surface">
        {steps.map((s, idx) => (
          <li key={s.id} className="flex items-center justify-between gap-3 p-4">
            <span className="font-medium">{idx + 1}. {s.label}</span>
            <Link to={`${navBase}/${s.path}`} className="text-sm underline">{t('ops.openStep')}</Link>
          </li>
        ))}
      </ol>
    </DocumentFrame>
  );
}
