import { Code2, Menu, Moon, Rows3, ShieldCheck, Sun } from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { z } from 'zod';
import { languageSchema } from '@erp/configuration-contracts';
import { useTranslation } from 'react-i18next';
import { Link, Outlet, useLocation, useNavigate } from 'react-router-dom';
import { Button, Dialog, cn, useTheme } from '@erp/design-system';
import { useSession } from '../session/SessionProvider';
import { useCompanyScope } from '../session/CompanyScope';
import { apiFetch } from '../api/http';
import { loadAndSetLanguage } from '../i18n';
import { routeRegistry } from '../routes/registry';
import { Breadcrumbs } from './Breadcrumbs';
import { BranchSelector } from './BranchSelector';
import { CommandPalette } from './CommandPalette';
import { CompanySelector } from './CompanySelector';
import { NotificationBell } from './NotificationBell';
import { QuickGuideButton } from './QuickGuideButton';
import { SideNav } from './SideNav';
import { detectDomainForPath, navDomains, routesForDomain, type NavDomainId } from './moduleDomains';

export function AppShell({ tenantId, companyId }: { tenantId: string; companyId: string }) {
  const { t } = useTranslation();
  const session = useSession();
  const { density, setDensity } = useTheme();
  const [darkMode, setDarkMode] = useState(false);
  useEffect(() => {
    document.documentElement.dataset.theme = darkMode ? 'dark' : 'light';
  }, [darkMode]);
  const [menuOpen, setMenuOpen] = useState(false);
  const scope = useCompanyScope();
  const location = useLocation();
  const navigate = useNavigate();

  const display = useQuery({
    queryKey: scope.key('display-settings'),
    queryFn: async ({ signal }) => z.object({ density: z.enum(['comfortable', 'compact']), locale: languageSchema }).parse(
      (await apiFetch<unknown>(`${scope.basePath}/me/display-settings`, { signal })).data),
    staleTime: 60_000,
    refetchInterval: 120_000,
  });
  useEffect(() => {
    if (display.data?.density) setDensity(display.data.density);
  }, [display.data?.density, setDensity]);
  useEffect(() => {
    void loadAndSetLanguage(display.data?.locale ?? 'vi');
  }, [display.data?.locale]);

  const base = `/t/${encodeURIComponent(tenantId)}/c/${encodeURIComponent(companyId)}`;
  const relPath = location.pathname.startsWith(base) ? location.pathname.slice(base.length).replace(/^\/+/, '') : '';
  const activeDomain: NavDomainId = detectDomainForPath(relPath);

  const visibleRoutes = useMemo(
    () => routeRegistry.filter((r) => r.nav && scope.can(r.permission)),
    [scope],
  );

  const visibleDomains = useMemo(
    () => navDomains
      .map((d) => ({ def: d, routes: routesForDomain(d.id, visibleRoutes) }))
      .filter((x) => x.routes.length > 0),
    [visibleRoutes],
  );

  function selectDomain(domainId: NavDomainId) {
    const found = visibleDomains.find((d) => d.def.id === domainId);
    const first = found?.routes[0];
    if (first) {
      void navigate(`${base}/${first.path}`);
    }
  }

  return (
    <div className="flex h-dvh flex-col bg-bg">
      <a href="#main" className="sr-only focus:not-sr-only focus:absolute focus:left-2 focus:top-2 focus:z-50 focus:rounded-control focus:bg-surface focus:p-2">
        {t('shell.skipToContent')}
      </a>
      <header className="flex h-14 shrink-0 items-center gap-3 border-b border-line bg-surface/95 px-4 backdrop-blur-xs">
        <Dialog
          open={menuOpen}
          onOpenChange={setMenuOpen}
          title={t('shell.mainNav')}
          placement="left"
          trigger={<Button variant="ghost" className="size-11 shrink-0 p-0 md:hidden" aria-label={t('shell.expandNav')}><Menu className="size-5" strokeWidth={1.5} aria-hidden /></Button>}
        >
          <SideNav base={base} mode="drawer" activeDomain={activeDomain} onSelectDomain={selectDomain} onNavigate={() => setMenuOpen(false)} />
        </Dialog>
        <Link to={`${base}/workspace`} className="hidden items-center gap-2 font-bold tracking-tight text-fg md:inline-flex">
          <span className="flex size-7 items-center justify-center rounded-control bg-gradient-to-br from-blue-700 to-indigo-700 text-xs font-extrabold text-white shadow-xs">E</span>
          <span>{t('common.appName')}</span>
        </Link>
        <CompanySelector tenantId={tenantId} companyId={companyId} />
        <BranchSelector />
        <div className="ml-auto flex items-center gap-1.5">
          <CommandPalette base={base} routes={visibleRoutes} />
          <NotificationBell />
          <QuickGuideButton />
          <Button
            variant="ghost"
            className="hidden sm:inline-flex"
            aria-label={darkMode ? t('shell.theme.dark') : t('shell.theme.light')}
            title={darkMode ? t('shell.theme.dark') : t('shell.theme.light')}
            onClick={() => setDarkMode((d) => !d)}
          >
            {darkMode ? <Sun className="size-4" strokeWidth={1.5} aria-hidden /> : <Moon className="size-4" strokeWidth={1.5} aria-hidden />}
          </Button>
          <Button
            variant="ghost"
            className="hidden sm:inline-flex"
            aria-label={density === 'comfortable' ? t('shell.density.comfortable') : t('shell.density.compact')}
            title={density === 'comfortable' ? t('shell.density.comfortable') : t('shell.density.compact')}
            onClick={() => setDensity(density === 'comfortable' ? 'compact' : 'comfortable')}
          >
            <Rows3 className="size-4" strokeWidth={1.5} aria-hidden />
          </Button>
          <Link to={`${base}/iam/sessions`} className="inline-flex min-h-9 items-center gap-1.5 rounded-control px-2.5 text-sm text-fg-muted hover:bg-muted hover:text-fg" aria-label={t('iam.sessions.myLink')}>
            <ShieldCheck className="size-4" strokeWidth={1.5} aria-hidden /><span className="hidden xl:inline">{t('iam.sessions.myLink')}</span>
          </Link>
          <span className="ml-1 hidden max-w-44 truncate rounded-full border border-line bg-muted/60 px-3 py-1 text-xs font-medium text-fg md:inline" title={session.user.displayName}>
            {session.user.displayName}
          </span>
        </div>
      </header>
      <nav aria-label={t('shell.mainNav')} className="hidden shrink-0 overflow-x-auto bg-gradient-to-r from-blue-900 via-blue-800 to-indigo-900 text-white shadow-xs md:block">
        <div className="flex items-center gap-1 px-3 py-1.5">
          {visibleDomains.map(({ def }) => {
            const isActive = def.id === activeDomain;
            return (
              <button
                key={def.id}
                type="button"
                onClick={() => selectDomain(def.id)}
                className={cn(
                  'inline-flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-control px-3 py-1.5 text-[13px] font-medium transition-all',
                  isActive ? 'bg-white text-blue-900 shadow-xs' : 'text-white/90 hover:bg-white/15 hover:text-white',
                )}
              >
                {def.id === 'developer' ? <Code2 className="size-3.5" strokeWidth={1.75} aria-hidden /> : null}
                <span>{t(`shell.domains.${def.id}`)}</span>
              </button>
            );
          })}
        </div>
      </nav>
      <div className="flex min-h-0 flex-1">
        <div className="hidden shrink-0 md:block">
          <SideNav base={base} activeDomain={activeDomain} onSelectDomain={selectDomain} />
        </div>
        <main id="main" tabIndex={-1} className="min-w-0 flex-1 overflow-auto p-4 md:p-6">
          <div className="mx-auto max-w-7xl">
            <Breadcrumbs />
            <Outlet />
          </div>
        </main>
      </div>
    </div>
  );
}
