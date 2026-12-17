import { Menu, Rows3, ShieldCheck } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { z } from 'zod';
import { languageSchema } from '@erp/configuration-contracts';
import { useTranslation } from 'react-i18next';
import { Link, Outlet } from 'react-router-dom';
import { Button, Dialog, useTheme } from '@erp/design-system';
import { useSession } from '../session/SessionProvider';
import { useCompanyScope } from '../session/CompanyScope';
import { apiFetch } from '../api/http';
import { Breadcrumbs } from './Breadcrumbs';
import { CompanySelector } from './CompanySelector';
import { SideNav } from './SideNav';

export function AppShell({ tenantId, companyId }: { tenantId: string; companyId: string }) {
  const { t, i18n } = useTranslation();
  const session = useSession();
  const { density, setDensity } = useTheme();
  const [menuOpen, setMenuOpen] = useState(false);
  const scope = useCompanyScope();
  const display = useQuery({
    queryKey: scope.key('display-settings'),
    queryFn: async ({ signal }) => z.object({ density: z.enum(['comfortable', 'compact']), locale: languageSchema }).parse(
      (await apiFetch<unknown>(`${scope.basePath}/me/display-settings`, { signal })).data),
    staleTime: 15_000,
    refetchInterval: 60_000,
  });
  useEffect(() => {
    if (display.data?.density) setDensity(display.data.density);
  }, [display.data?.density, setDensity]);
  useEffect(() => {
    void i18n.changeLanguage(display.data?.locale ?? 'vi');
  }, [display.data?.locale, i18n]);
  const base = `/t/${encodeURIComponent(tenantId)}/c/${encodeURIComponent(companyId)}`;

  return (
    <div className="flex h-dvh flex-col">
      <a href="#main" className="sr-only focus:not-sr-only focus:absolute focus:left-2 focus:top-2 focus:z-50 focus:rounded-control focus:bg-surface focus:p-2">
        {t('shell.skipToContent')}
      </a>
      <header className="flex h-16 shrink-0 items-center gap-3 border-b border-line bg-surface px-4">
        <Dialog
          open={menuOpen}
          onOpenChange={setMenuOpen}
          title={t('shell.mainNav')}
          placement="left"
          trigger={<Button variant="ghost" className="size-11 shrink-0 p-0 md:hidden" aria-label={t('shell.expandNav')}><Menu className="size-5" strokeWidth={1.5} aria-hidden /></Button>}
        >
          <SideNav base={base} mode="drawer" onNavigate={() => setMenuOpen(false)} />
        </Dialog>
        <span className="hidden font-semibold tracking-tight md:inline">{t('common.appName')}</span>
        <CompanySelector tenantId={tenantId} companyId={companyId} />
        <div className="ml-auto flex items-center gap-1">
          <Button
            variant="ghost"
            className="hidden sm:inline-flex"
            aria-label={density === 'comfortable' ? t('shell.density.comfortable') : t('shell.density.compact')}
            title={density === 'comfortable' ? t('shell.density.comfortable') : t('shell.density.compact')}
            onClick={() => setDensity(density === 'comfortable' ? 'compact' : 'comfortable')}
          >
            <Rows3 className="size-4" strokeWidth={1.5} aria-hidden />
          </Button>
          <Link to={`${base}/iam/sessions`} className="inline-flex min-h-11 items-center gap-2 rounded-control px-2 text-sm text-fg-muted hover:bg-muted hover:text-fg" aria-label={t('iam.sessions.myLink')}>
            <ShieldCheck className="size-4" strokeWidth={1.5} aria-hidden /><span className="hidden lg:inline">{t('iam.sessions.myLink')}</span>
          </Link>
          <span className="ml-2 hidden max-w-48 truncate text-sm text-fg-muted md:inline" title={session.user.displayName}>{session.user.displayName}</span>
        </div>
      </header>
      <div className="flex min-h-0 flex-1">
        <div className="hidden shrink-0 md:block"><SideNav base={base} /></div>
        <main id="main" tabIndex={-1} className="min-w-0 flex-1 overflow-auto p-4 md:p-6">
          <Breadcrumbs />
          <Outlet />
        </main>
      </div>
    </div>
  );
}
