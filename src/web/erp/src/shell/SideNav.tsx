import {
  Activity, BadgeDollarSign, BarChart3, BookOpen, Boxes, Building2, Database, FileText, Globe, Landmark, LayoutDashboard, ListChecks, PanelLeftClose, PanelLeftOpen,
  Percent, Plug, Receipt, Scale, Search, ShieldCheck, ShoppingCart, SlidersHorizontal, Truck, Users, Wrench, WalletCards, type LucideIcon,
} from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { NavLink } from 'react-router-dom';
import { cn } from '@erp/design-system';
import { routeRegistry, type ModuleCode } from '../routes/registry';
import { useCompanyScope } from '../session/CompanyScope';
import { navDomains, routesForDomain, type NavDomainId } from './moduleDomains';

const moduleIcon: Record<ModuleCode, LucideIcon> = {
  UXD: LayoutDashboard, FND: Building2, IAM: ShieldCheck, MDM: Database, WFL: ListChecks, DOC: FileText,
  CRM: Users, SAL: ShoppingCart, PUR: Truck, INV: Boxes, WMS: Boxes, SCM: Truck, PLN: Activity, MFG: Wrench, QMS: ShieldCheck, MNT: Wrench,
  FIN: BookOpen, AR: Receipt, AP: WalletCards, CAS: Landmark, TAX: Percent, AST: Wrench, BUD: Scale, CST: BarChart3, HRM: Users, PAY: BadgeDollarSign,
  PRJ: ListChecks, SVC: Wrench, RET: ShoppingCart, ICO: Building2, CON: Scale, EPM: BarChart3, GRC: Scale, INT: Plug, BIA: BarChart3, OPS: Activity, EXT: Plug, CFG: SlidersHorizontal, WEB: Globe,
};
const moduleOrder: ModuleCode[] = [
  'UXD', 'CRM', 'SAL', 'PUR', 'INV', 'WMS', 'SCM', 'PLN', 'MFG', 'QMS', 'MNT',
  'AR', 'AP', 'CAS', 'FIN', 'ICO', 'CON', 'EPM', 'BUD', 'CST', 'TAX', 'AST', 'HRM', 'PAY', 'PRJ', 'SVC', 'RET', 'BIA',
  'MDM', 'WFL', 'DOC', 'FND', 'IAM', 'GRC', 'INT', 'OPS', 'EXT', 'CFG', 'WEB',
];

/** Menu chỉ chứa route người dùng có quyền xem; ẩn menu không thay authorization server. */
export function SideNav({
  base,
  mode = 'desktop',
  activeDomain = 'home',
  onSelectDomain,
  onNavigate,
}: {
  base: string;
  mode?: 'desktop' | 'drawer';
  activeDomain?: NavDomainId;
  onSelectDomain?: (domainId: NavDomainId) => void;
  onNavigate?: () => void;
}) {
  const { t } = useTranslation();
  const { can } = useCompanyScope();
  const [collapsed, setCollapsed] = useState(false);
  const [filter, setFilter] = useState('');
  const isCollapsed = mode === 'desktop' && collapsed;

  const visibleAll = useMemo(
    () => routeRegistry.filter((r) => r.nav && can(r.permission)),
    [can],
  );

  const groups = useMemo(() => {
    const scoped = mode === 'drawer' ? visibleAll : routesForDomain(activeDomain, visibleAll);
    const q = filter.trim().toLowerCase();
    const filtered = q
      ? scoped.filter((r) => t(`routes.${r.capability}:${r.path}`).toLowerCase().includes(q) || r.capability.toLowerCase().includes(q))
      : scoped;
    return moduleOrder
      .map((m) => ({ module: m, items: filtered.filter((r) => r.module === m) }))
      .filter((g) => g.items.length > 0);
  }, [activeDomain, filter, mode, t, visibleAll]);

  return (
    <nav
      aria-label={t('shell.mainNav')}
      className={cn('flex shrink-0 flex-col bg-surface', mode === 'drawer' ? 'h-full w-full' : 'h-full border-r border-line', isCollapsed ? 'w-14' : mode === 'desktop' && 'w-64')}
    >
      {!isCollapsed && mode === 'desktop' ? (
        <div className="space-y-2 border-b border-line px-3 py-2.5">
          <div className="px-1 text-xs font-bold uppercase tracking-wider text-accent">
            {t(`shell.domains.${activeDomain}`)}
          </div>
          <div className="relative">
            <Search className="pointer-events-none absolute left-2.5 top-2 size-3.5 text-fg-muted" aria-hidden />
            <input
              value={filter}
              onChange={(e) => setFilter(e.target.value)}
              placeholder="Lọc menu..."
              className="h-7 w-full rounded-control border border-line bg-muted/50 pl-7 pr-2 text-xs text-fg outline-none focus:border-accent focus:bg-surface"
            />
          </div>
        </div>
      ) : null}
      <div className="flex-1 overflow-y-auto py-2">
        {groups.map((g) => {
          const Icon = moduleIcon[g.module];
          const first = g.items[0]!;
          return (
            <div key={g.module} className="mb-2.5">
              {isCollapsed ? (
                <NavLink
                  to={`${base}/${first.path}`}
                  title={t(`modules.${g.module}`)}
                  aria-label={t(`modules.${g.module}`)}
                  onClick={onNavigate}
                  className="mx-auto flex size-9 items-center justify-center rounded-control text-fg-muted hover:bg-muted hover:text-fg"
                >
                  <Icon className="size-4" strokeWidth={1.5} aria-hidden />
                </NavLink>
              ) : (
                <>
                  <h2 className="flex items-center gap-2 px-4 py-1.5 text-[11px] font-semibold uppercase tracking-wide text-fg-muted">
                    <Icon className="size-3.5" strokeWidth={1.75} aria-hidden />
                    {t(`modules.${g.module}`)}
                  </h2>
                  <ul className="space-y-0.5 px-2">
                    {g.items.map((r) => (
                      <li key={r.path}>
                        <NavLink
                          to={`${base}/${r.path}`}
                          onClick={onNavigate}
                          className={({ isActive }) =>
                            cn('flex min-h-9 items-center rounded-control px-3 pl-6 text-[13px] transition-colors',
                              isActive
                                ? 'bg-accent-soft font-semibold text-accent shadow-2xs'
                                : 'text-fg-muted hover:bg-muted/70 hover:text-fg')}
                        >
                          {t(`routes.${r.capability}:${r.path}`)}
                        </NavLink>
                      </li>
                    ))}
                  </ul>
                </>
              )}
            </div>
          );
        })}
        {!isCollapsed && mode === 'desktop' && activeDomain === 'home' && onSelectDomain && !filter ? (
          <div className="mt-3 border-t border-line px-2 pt-2.5">
            <div className="px-2 pb-1 text-[11px] font-semibold uppercase tracking-wide text-fg-muted">Phân hệ nhanh</div>
            {navDomains.filter((d) => d.id !== 'home').map((d) => (
              <button
                key={d.id}
                type="button"
                onClick={() => onSelectDomain(d.id)}
                className="flex min-h-8 w-full items-center rounded-control px-3 text-left text-[13px] text-fg-muted transition-colors hover:bg-muted/70 hover:text-fg"
              >
                {t(`shell.domains.${d.id}`)}
              </button>
            ))}
          </div>
        ) : null}
      </div>
      {mode === 'desktop' ? <button
        type="button"
        onClick={() => setCollapsed((c) => !c)}
        aria-label={collapsed ? t('shell.expandNav') : t('shell.collapseNav')}
        title={collapsed ? t('shell.expandNav') : t('shell.collapseNav')}
        className="flex h-10 items-center justify-center border-t border-line text-fg-muted transition-colors hover:bg-muted hover:text-fg"
      >
        {collapsed ? <PanelLeftOpen className="size-4" strokeWidth={1.5} /> : <PanelLeftClose className="size-4" strokeWidth={1.5} />}
      </button> : null}
    </nav>
  );
}
