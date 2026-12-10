import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { ErrorState, LoadingState, PermissionDeniedState, formatDate } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { isApiError } from '../api/problem';
import { TenantScopeLabel } from '../identity/IdentityShared';
import { getEntitlement, getTenantInfo } from './api';

export function TenantOverviewPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const query = useQuery({ queryKey: scope.key('fnd', 'tenant'), queryFn: ({ signal }) => getTenantInfo(tenantBasePath(scope.tenantId), signal), enabled: scope.can('fnd.tenant.view') });
  if (!scope.can('fnd.tenant.view')) return <PermissionDeniedState />;
  if (query.isPending) return <LoadingState />;
  if (query.isError) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  const item = query.data;
  return <section className="mx-auto mt-3 max-w-4xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('foundation.tenantTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('foundation.tenantDesc')}</p></div>
    <TenantScopeLabel />
    <dl className="grid gap-4 rounded-surface border border-line bg-surface p-5 text-sm sm:grid-cols-2">
      <div><dt className="text-fg-muted">{t('foundation.code')}</dt><dd className="font-medium">{item.code}</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.name')}</dt><dd className="font-medium">{item.name}</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.plan')}</dt><dd className="font-medium">{item.planId}</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.region')}</dt><dd className="font-medium">{item.homeRegion}</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.cell')}</dt><dd className="font-medium">{item.cellId}</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.onboarding')}</dt><dd className="font-medium">{item.onboardingState} · {item.state}</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.routingVersion')}</dt><dd className="font-medium">{item.routingVersion}</dd></div>
      <div><dt className="text-fg-muted">{t('iam.sessions.issued')}</dt><dd className="font-medium">{formatDate(item.createdAt, { locale: i18n.language, withTime: true })}</dd></div>
    </dl>
  </section>;
}

export function EntitlementsPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const query = useQuery({ queryKey: scope.key('fnd', 'entitlement'), queryFn: ({ signal }) => getEntitlement(tenantBasePath(scope.tenantId), signal), enabled: scope.can('fnd.entitlement.view') });
  if (!scope.can('fnd.entitlement.view')) return <PermissionDeniedState />;
  if (query.isPending) return <LoadingState />;
  if (query.isError) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  const item = query.data;
  return <section className="mx-auto mt-3 max-w-4xl space-y-5">
    <div><h1 className="text-2xl font-semibold tracking-tight">{t('foundation.entitlementTitle')}</h1><p className="mt-1 text-sm text-fg-muted">{t('foundation.entitlementDesc')}</p></div>
    <TenantScopeLabel />
    <dl className="grid gap-4 rounded-surface border border-line bg-surface p-5 text-sm sm:grid-cols-2">
      <div><dt className="text-fg-muted">{t('foundation.plan')}</dt><dd className="font-medium">{item.planCode} ({item.state})</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.usersQuota')}</dt><dd className="font-medium">{item.activeUsers} / {item.maxUsers}</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.companiesQuota')}</dt><dd className="font-medium">{item.activeCompanies} / {item.maxCompanies}</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.storageQuota')}</dt><dd className="font-medium">{item.maxStorageGb} GB</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.apiLimit')}</dt><dd className="font-medium">{item.apiRpmLimit}</dd></div>
      <div><dt className="text-fg-muted">{t('foundation.graceDays')}</dt><dd className="font-medium">{item.graceDays}</dd></div>
      <div className="sm:col-span-2"><dt className="text-fg-muted">{t('foundation.modules')}</dt><dd className="mt-1 flex flex-wrap gap-1">{item.enabledModules.map((m) => <span key={m} className="rounded-control bg-muted px-2 py-0.5 text-xs">{m}</span>)}</dd></div>
    </dl>
  </section>;
}
