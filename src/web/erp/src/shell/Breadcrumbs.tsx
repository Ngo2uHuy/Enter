import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useMatches, useParams } from 'react-router-dom';
import type { RouteDef } from '../routes/registry';

export function Breadcrumbs() {
  const { t, i18n } = useTranslation();
  const { tenantId, companyId } = useParams();
  const def = useMatches().map((m) => (m.handle as { def?: RouteDef } | undefined)?.def).find(Boolean);
  const title = def ? t(`routes.${def.capability}:${def.path}`) : '';

  useEffect(() => {
    if (!def) return;
    document.title = `${title} — ${t('common.appName')}`;
  }, [def, title, t, i18n.language]);

  if (!def) return null;
  const home = `/t/${tenantId}/c/${companyId}/workspace`;
  return (
    <nav aria-label={t('shell.breadcrumb')} className="text-xs text-fg-muted">
      <ol className="flex flex-wrap items-center gap-1">
        <li><Link to={home} className="hover:text-fg hover:underline">{t('common.home')}</Link></li>
        <li aria-hidden>/</li>
        <li>{t(`modules.${def.module}`)}</li>
        <li aria-hidden>/</li>
        <li aria-current="page" className="text-fg">{title}</li>
      </ol>
    </nav>
  );
}
