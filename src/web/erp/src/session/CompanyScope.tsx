import { useQuery } from '@tanstack/react-query';
import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react';
import { companyBasePath } from '@erp/api-client';
import { ErrorState, LoadingState } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { isApiError } from '../api/problem';
import { scopedKey, type QueryScope } from '../api/queryKeys';
import { permissionsSchema } from './types';

export interface CompanyScopeValue extends QueryScope {
  basePath: string;
  can: (permission: string) => boolean;
  /** Key TanStack Query đã gắn tenant/company/permissionVersion. */
  key: (...parts: readonly unknown[]) => readonly unknown[];
  /** Chi nhánh đang chọn trong công ty (null = tất cả chi nhánh). */
  activeBranchId: string | null;
  setActiveBranchId: (branchId: string | null) => void;
}

const Ctx = createContext<CompanyScopeValue | null>(null);

function branchStorageKey(tenantId: string, companyId: string) {
  return `erp.branch.${tenantId}.${companyId}`;
}

/** Quyền chỉ để ẩn/hiện UI (UX-R03); server luôn kiểm quyền lại. */
export function CompanyScopeProvider({
  tenantId, companyId, children,
}: { tenantId: string; companyId: string; children: ReactNode }) {
  const basePath = companyBasePath(tenantId, companyId);
  const [branchMap, setBranchMap] = useState<Record<string, string | null>>({});
  const storageKey = branchStorageKey(tenantId, companyId);
  const activeBranchId = branchMap[storageKey] ?? null;

  const setActiveBranchId = useCallback((branchId: string | null) => {
    setBranchMap((prev) => ({ ...prev, [storageKey]: branchId }));
  }, [storageKey]);

  const q = useQuery({
    queryKey: ['t', tenantId, 'c', companyId, 'permissions'],
    queryFn: async ({ signal }) =>
      permissionsSchema.parse((await apiFetch<unknown>(`${basePath}/me/permissions`, { signal })).data),
  });

  const value = useMemo<CompanyScopeValue | null>(() => {
    if (!q.data) return null;
    const granted = new Set(q.data.permissions);
    const scope: QueryScope = { tenantId, companyId, permissionVersion: q.data.permissionVersion };
    return {
      ...scope,
      basePath,
      can: (p) => granted.has(p),
      key: (...parts) => scopedKey(scope, ...parts),
      activeBranchId,
      setActiveBranchId,
    };
  }, [q.data, tenantId, companyId, basePath, activeBranchId, setActiveBranchId]);

  if (q.isPending) return <LoadingState className="min-h-screen" />;
  if (q.isError || !value) {
    return (
      <div className="mx-auto max-w-lg p-6">
        <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} />
      </div>
    );
  }
  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}

export function useCompanyScope(): CompanyScopeValue {
  const v = useContext(Ctx);
  if (!v) throw new Error('useCompanyScope cần CompanyScopeProvider');
  return v;
}
