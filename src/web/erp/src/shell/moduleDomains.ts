import type { ModuleCode, RouteDef } from '../routes/registry';

export type NavDomainId =
  | 'home'
  | 'setup'
  | 'sales'
  | 'purchasing'
  | 'inventory'
  | 'manufacturing'
  | 'quality'
  | 'mgmtAccounting'
  | 'hrmPayroll'
  | 'taxAccounting'
  | 'reports'
  | 'developer';

export interface NavDomainDef {
  id: NavDomainId;
  modules: readonly ModuleCode[];
  /** Route paths also surfaced under this domain (e.g. financial reports under Báo cáo). */
  extraPaths?: readonly string[];
}

export const navDomains: readonly NavDomainDef[] = [
  { id: 'home', modules: ['UXD'] },
  { id: 'setup', modules: ['FND', 'IAM', 'MDM', 'WFL', 'DOC', 'CFG', 'GRC', 'WEB'] },
  { id: 'sales', modules: ['SAL', 'CRM', 'RET', 'SVC'] },
  { id: 'purchasing', modules: ['PUR', 'SCM'] },
  { id: 'inventory', modules: ['INV', 'WMS'] },
  { id: 'manufacturing', modules: ['MFG', 'PLN', 'MNT', 'PRJ'] },
  { id: 'quality', modules: ['QMS'] },
  { id: 'mgmtAccounting', modules: ['FIN', 'AR', 'AP', 'CAS', 'AST', 'CST', 'BUD', 'ICO', 'CON', 'EPM'] },
  { id: 'hrmPayroll', modules: ['HRM', 'PAY'] },
  { id: 'taxAccounting', modules: ['TAX'] },
  {
    id: 'reports',
    modules: ['BIA'],
    extraPaths: ['finance/reports', 'finance/trial-balance', 'finance/cash-flow', 'finance/statutory-reports'],
  },
  { id: 'developer', modules: ['INT', 'OPS', 'EXT'] },
];

export function routesForDomain(domainId: NavDomainId, visibleRoutes: readonly RouteDef[]): RouteDef[] {
  const def = navDomains.find((d) => d.id === domainId);
  if (!def) return [...visibleRoutes];
  const extraSet = new Set(def.extraPaths ?? []);
  const modSet = new Set<ModuleCode>(def.modules);
  return visibleRoutes.filter((r) => modSet.has(r.module) || extraSet.has(r.path));
}

export function detectDomainForPath(relativePath: string): NavDomainId {
  const clean = relativePath.replace(/^\/+/, '');
  for (const d of navDomains) {
    if (d.extraPaths?.some((p) => clean === p || clean.startsWith(`${p}/`))) {
      return d.id;
    }
  }
  const matchedRoute = (mod: ModuleCode) => navDomains.find((d) => d.modules.includes(mod))?.id;
  if (clean === '' || clean.startsWith('workspace')) return 'home';
  if (clean.startsWith('foundation') || clean.startsWith('iam') || clean.startsWith('master-data') || clean.startsWith('approvals') || clean.startsWith('documents') || clean.startsWith('configuration') || clean.startsWith('governance') || clean.startsWith('web') || clean.startsWith('enterprise') || clean.startsWith('global/residency')) return 'setup';
  if (clean.startsWith('sales') || clean.startsWith('crm') || clean.startsWith('retail') || clean.startsWith('service')) return 'sales';
  if (clean.startsWith('purchasing') || clean.startsWith('scm')) return 'purchasing';
  if (clean.startsWith('inventory') || clean.startsWith('wms')) return 'inventory';
  if (clean.startsWith('mfg') || clean.startsWith('projects')) return 'manufacturing';
  if (clean.startsWith('qms')) return 'quality';
  if (clean.startsWith('finance') || clean.startsWith('receivables') || clean.startsWith('payables') || clean.startsWith('cash') || clean.startsWith('assets') || clean.startsWith('budget') || clean.startsWith('intercompany') || clean.startsWith('consolidation') || clean.startsWith('epm') || clean.startsWith('global/restatements')) return 'mgmtAccounting';
  if (clean.startsWith('hrm') || clean.startsWith('payroll')) return 'hrmPayroll';
  if (clean.startsWith('tax')) return 'taxAccounting';
  if (clean.startsWith('analytics')) return 'reports';
  if (clean.startsWith('integration') || clean.startsWith('operations') || clean.startsWith('extensions') || clean.startsWith('global/ai-governance')) return 'developer';
  return matchedRoute('UXD') ?? 'home';
}
