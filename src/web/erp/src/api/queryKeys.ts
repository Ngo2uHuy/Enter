export interface QueryScope {
  tenantId: string;
  companyId: string;
  /** Đổi khi quyền thay đổi/revoke -> cache cũ không tái dùng. */
  permissionVersion: string;
}

/** Prefix chung để xoá toàn bộ cache của một company khi đổi context. */
export const companyKeyPrefix = (tenantId: string, companyId: string) => ['t', tenantId, 'c', companyId] as const;

export const scopedKey = (s: QueryScope, ...parts: readonly unknown[]) =>
  [...companyKeyPrefix(s.tenantId, s.companyId), 'pv', s.permissionVersion, ...parts] as const;
