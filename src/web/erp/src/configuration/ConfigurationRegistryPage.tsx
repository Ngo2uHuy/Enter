import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { tenantBasePath } from '@erp/api-client';
import { ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { isApiError } from '../api/problem';
import { useCompanyScope } from '../session/CompanyScope';
import { configRegistry } from './api';

/** Registry chỉ đọc; đăng ký key/schema qua release, không có trình sửa rule/SQL/JS. */
export function ConfigurationRegistryPage() {
  const { t } = useTranslation();
  const scope = useCompanyScope();
  const query = useQuery({
    queryKey: scope.key('configuration-registry'),
    queryFn: ({ signal }) => configRegistry(tenantBasePath(scope.tenantId), signal),
    enabled: scope.can('cfg.registry.view'),
  });
  if (!scope.can('cfg.registry.view')) return <PermissionDeniedState />;
  if (query.isPending) return <LoadingState />;
  if (query.isError) return <ErrorState problem={isApiError(query.error) ? query.error.toProblem() : null} onRetry={() => void query.refetch()} />;
  return <section className="mx-auto mt-3 max-w-5xl">
    <h1 className="text-2xl font-semibold tracking-tight">{t('configuration.registryTitle')}</h1>
    <p className="mt-1 text-sm text-fg-muted">{t('configuration.registryHint')}</p>
    <div className="mt-6 grid gap-4 md:grid-cols-2">
      {query.data.map((entry) => <article key={entry.key} className="rounded-surface border border-line bg-surface p-5">
        <h2 className="font-semibold">{t(`configuration.keys.${entry.key}`, { defaultValue: entry.description })}</h2>
        <p className="mt-1 break-all font-mono text-xs text-fg-muted">{entry.key}</p>
        <dl className="mt-4 space-y-3 text-sm">
          <div className="flex justify-between gap-4"><dt className="text-fg-muted">{t('configuration.scopes')}</dt><dd>{entry.allowedScopes.map((item) => t(`configuration.sources.${item}`)).join(', ')}</dd></div>
          <div className="flex justify-between gap-4"><dt className="text-fg-muted">{t('configuration.owner')}</dt><dd>{t(`configuration.owners.${entry.owner}`)}</dd></div>
          <div className="flex justify-between gap-4"><dt className="text-fg-muted">{t('configuration.schemaVersion')}</dt><dd>{entry.schemaVersion}</dd></div>
          <div className="flex justify-between gap-4"><dt className="text-fg-muted">{t('configuration.approval')}</dt><dd>{t(entry.sensitive ? 'configuration.independent' : 'configuration.notRequired')}</dd></div>
        </dl>
        <p className="mt-4 border-t border-line pt-3 text-xs text-fg-muted">{t('configuration.replacePolicy')}</p>
      </article>)}
    </div>
  </section>;
}
