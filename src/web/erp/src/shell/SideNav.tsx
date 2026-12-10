import {
  Activity, BookOpen, Boxes, Building2, Database, FileText, Landmark, LayoutDashboard, ListChecks, PanelLeftClose, PanelLeftOpen,
  Percent, Plug, Receipt, Scale, ShieldCheck, ShoppingCart, SlidersHorizontal, Truck, Wrench, WalletCards, type LucideIcon,
} from 'lucide-react';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { NavLink } from 'react-router-dom';
import { cn } from '@erp/design-system';
import { routeRegistry, type ModuleCode } from '../routes/registry';
import { useCompanyScope } from '../session/CompanyScope';

const moduleIcon: Record<ModuleCode, LucideIcon> = {
  UXD: LayoutDashboard, FND: Building2, IAM: ShieldCheck, MDM: Database, WFL: ListChecks, DOC: FileText,
  SAL: ShoppingCart, PUR: Truck, INV: Boxes, FIN: BookOpen, AR: Receipt, AP: WalletCards, CAS: Landmark,
  TAX: Percent, AST: Wrench, GRC: Scale, INT: Plug, OPS: Activity, CFG: SlidersHorizontal,
};
const moduleOrder: ModuleCode[] = [
  'UXD', 'SAL', 'PUR', 'INV', 'AR', 'AP', 'CAS', 'FIN', 'TAX', 'AST', 'MDM', 'WFL', 'DOC',
  'FND', 'IAM', 'GRC', 'INT', 'OPS', 'CFG',
];

/** Menu chỉ chứa route người dùng có quyền xem; ẩn menu không thay authorization server. */
export function SideNav({ base, mode = 'desktop', onNavigate }: { base: string; mode?: 'desktop' | 'drawer'; onNavigate?: () => void }) {
  const { t } = useTranslation();
  const { can } = useCompanyScope();
  const [collapsed, setCollapsed] = useState(false);
  const isCollapsed = mode === 'desktop' && collapsed;

  const groups = useMemo(() => {
    const visible = routeRegistry.filter((r) => r.nav && can(r.permission));
    return moduleOrder
      .map((m) => ({ module: m, items: visible.filter((r) => r.module === m) }))
      .filter((g) => g.items.length > 0);
  }, [can]);

  return (
    <nav
      aria-label={t('shell.mainNav')}
      className={cn('flex shrink-0 flex-col bg-surface', mode === 'drawer' ? 'h-full w-full' : 'h-full border-r border-line', isCollapsed ? 'w-14' : mode === 'desktop' && 'w-60')}
    >
      <div className="flex-1 overflow-y-auto py-2">
        {groups.map((g) => {
          const Icon = moduleIcon[g.module];
          const first = g.items[0]!;
          return (
            <div key={g.module} className="mb-2">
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
                  <h2 className="flex items-center gap-2 px-4 py-2 text-xs font-medium text-fg-muted">
                    <Icon className="size-3.5" strokeWidth={1.5} aria-hidden />
                    {t(`modules.${g.module}`)}
                  </h2>
                  <ul>
                    {g.items.map((r) => (
                      <li key={r.path}>
                        <NavLink
                          to={`${base}/${r.path}`}
                          onClick={onNavigate}
                          className={({ isActive }) =>
                            cn('mx-2 flex min-h-11 items-center rounded-control px-3 pl-7 text-sm text-fg-muted hover:bg-muted hover:text-fg',
                              isActive && 'bg-accent-soft font-medium text-accent')}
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
      </div>
      {mode === 'desktop' ? <button
        type="button"
        onClick={() => setCollapsed((c) => !c)}
        aria-label={collapsed ? t('shell.expandNav') : t('shell.collapseNav')}
        title={collapsed ? t('shell.expandNav') : t('shell.collapseNav')}
        className="flex h-10 items-center justify-center border-t border-line text-fg-muted hover:bg-muted hover:text-fg"
      >
        {collapsed ? <PanelLeftOpen className="size-4" strokeWidth={1.5} /> : <PanelLeftClose className="size-4" strokeWidth={1.5} />}
      </button> : null}
    </nav>
  );
}
