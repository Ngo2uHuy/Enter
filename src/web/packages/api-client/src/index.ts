// Hợp đồng client viết tay (không phải output generated). Types sinh ra nằm ở ./generated/schema.d.ts
// sau `npm run generate:api`; import qua `@erp/api-client/generated` khi đã có spec backend.

/** Số tiền/số lượng/tỷ lệ luôn là chuỗi decimal máy ("1234.56"), không bao giờ JS number. */
export type DecimalString = string & { readonly __decimal?: never };

export const headers = {
  idempotencyKey: 'Idempotency-Key',
  ifMatch: 'If-Match',
  etag: 'ETag',
  retryAfter: 'Retry-After',
  csrf: 'X-CSRF-Token',
  correlationId: 'X-Correlation-Id',
} as const;

/** RFC 9457 + mở rộng ERP (code ổn định, field errors, correlation). */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  code?: string;
  correlationId?: string;
  errors?: ReadonlyArray<{ field: string; code?: string; message: string }>;
}

export interface CursorPage<T> {
  items: readonly T[];
  nextCursor: string | null;
  prevCursor?: string | null;
}

/** Base path company data khớp BLUEPRINT §5. */
export function companyBasePath(tenantId: string, companyId: string): string {
  return `/api/v1/tenants/${encodeURIComponent(tenantId)}/companies/${encodeURIComponent(companyId)}`;
}
export function tenantBasePath(tenantId: string): string {
  return `/api/v1/tenants/${encodeURIComponent(tenantId)}`;
}
