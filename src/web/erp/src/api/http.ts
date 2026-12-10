import { headers } from '@erp/api-client';
import { config } from '../config';
import { isUnsafeMethod, readCsrfToken } from './csrf';
import { ApiError, kindFromStatus, readProblem } from './problem';

export type HttpMethod = 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';

export interface RequestOptions {
  method?: HttpMethod;
  query?: Record<string, string | number | boolean | null | undefined>;
  /** JSON body. Tiền/số lượng phải là decimal string. */
  body?: unknown;
  signal?: AbortSignal;
  /** ETag đã đọc; gửi If-Match cho PATCH/command trên bản ghi có version. */
  ifMatch?: string;
  /** Bắt buộc khi sideEffect (mutation có tác động nghiệp vụ: post/pay/issue...). */
  idempotencyKey?: string;
  sideEffect?: boolean;
  timeoutMs?: number;
}

export interface ApiResponse<T> {
  data: T;
  etag: string | null;
  location: string | null;
  status: number;
}

type UnauthenticatedHandler = () => void;
let onUnauthenticated: UnauthenticatedHandler | null = null;
export const setUnauthenticatedHandler = (h: UnauthenticatedHandler | null) => { onUnauthenticated = h; };

function buildUrl(path: string, query?: RequestOptions['query']): string {
  if (!path.startsWith('/')) throw new Error('Đường dẫn API phải bắt đầu bằng "/" (same-origin).');
  if (!query) return path;
  const sp = new URLSearchParams();
  for (const [k, v] of Object.entries(query)) if (v !== undefined && v !== null) sp.set(k, String(v));
  const qs = sp.toString();
  return qs ? `${path}?${qs}` : path;
}

/**
 * Fetch wrapper duy nhất của ERP: same-origin + cookie phiên BFF, CSRF cho unsafe method,
 * Idempotency-Key / If-Match, ProblemDetails -> ApiError. Không giữ token ở JS.
 */
export async function apiFetch<T>(path: string, opts: RequestOptions = {}): Promise<ApiResponse<T>> {
  const method = opts.method ?? 'GET';
  const unsafe = isUnsafeMethod(method);
  if (opts.sideEffect && !opts.idempotencyKey) {
    throw new Error('Mutation có side effect bắt buộc Idempotency-Key (BLUEPRINT §5).');
  }

  const correlationId = crypto.randomUUID();
  const h = new Headers({ Accept: 'application/json, application/problem+json', [headers.correlationId]: correlationId });
  if (opts.body !== undefined) h.set('Content-Type', 'application/json');
  if (unsafe) {
    const csrf = readCsrfToken();
    if (csrf) h.set(headers.csrf, csrf);
  }
  if (opts.idempotencyKey) h.set(headers.idempotencyKey, opts.idempotencyKey);
  if (opts.ifMatch) h.set(headers.ifMatch, opts.ifMatch);

  const timeout = AbortSignal.timeout(opts.timeoutMs ?? config.apiTimeoutMs);
  const signal = opts.signal ? AbortSignal.any([opts.signal, timeout]) : timeout;

  let res: Response;
  try {
    res = await fetch(buildUrl(path, opts.query), {
      method,
      headers: h,
      credentials: 'include',
      signal,
      body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined,
    });
  } catch (cause) {
    if (opts.signal?.aborted) throw cause; // huỷ chủ động, để TanStack Query xử lý
    // Mutation timeout/mạng đứt: server có thể đã xử lý -> không báo thành công/thất bại giả.
    throw new ApiError({ kind: unsafe ? 'unknownOutcome' : 'network', correlationId, cause });
  }

  const etag = res.headers.get(headers.etag);
  if (!res.ok) {
    const problem = await readProblem(res);
    const retryAfter = Number.parseInt(res.headers.get(headers.retryAfter) ?? '', 10);
    const err = new ApiError({
      kind: kindFromStatus(res.status),
      status: res.status,
      problem,
      correlationId: res.headers.get(headers.correlationId) ?? problem?.correlationId ?? correlationId,
      retryAfterSeconds: Number.isFinite(retryAfter) ? retryAfter : null,
    });
    if (err.kind === 'unauthenticated') onUnauthenticated?.();
    throw err;
  }

  const hasBody = res.status !== 204 && (res.headers.get('content-type') ?? '').includes('json');
  const data = (hasBody ? await res.json() : undefined) as T;
  return { data, etag, location: res.headers.get('Location'), status: res.status };
}
